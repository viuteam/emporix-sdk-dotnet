using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Viu.Emporix.Tests;

/// <summary>
/// The platform services: IAM, schemas, sites, vendors, currencies, countries,
/// webhooks, units, sequential identifiers, configuration and session context.
/// </summary>
/// <remarks>
/// Weighted towards what a defect would hide: calls that consume something and
/// must never be retried, the two scopes of configuration, and the places where
/// «me» and an explicit id are different endpoints rather than one with a
/// parameter.
/// </remarks>
public class PlatformWaveTests
{
    private static IOptions<EmporixOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new EmporixOptions { Tenant = "acme" });

    private static EmporixHttpClient Http(StubHttpMessageHandler handler)
        => new(new HttpClient(handler), Options());

    private static string Uri(StubHttpMessageHandler handler, int index = 0)
        => handler.RequestUris[index].PathAndQuery;

    private static bool IsRepeatable(StubHttpMessageHandler handler)
        => handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Idempotent, out bool v) && v;

    private static string? ContentLanguage(StubHttpMessageHandler handler)
        => handler.LastRequest!.Content!.Headers.TryGetValues("Content-Language", out IEnumerable<string>? values)
            ? string.Join(",", values)
            : null;

    // ---------- Sequential identifiers ----------

    [Fact]
    public async Task Taking_the_next_identifier_is_never_repeatable()
    {
        // A retry burns a second number and leaves a gap in a sequence that is
        // usually expected to have none — an invoice range, typically.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"ORD-1"}""");
        SequentialIdService ids = new(Http(handler), Options());

        await ids.NextAsync("order", new SequentialIdModels.NextIdCommandRequest());

        Assert.Equal("/sequential-id/acme/schemas/types/order/nextId", Uri(handler));
        Assert.False(IsRepeatable(handler));
    }

    [Fact]
    public async Task The_batch_identifier_call_is_not_tenant_scoped()
    {
        // Emporix's own shape, and easy to «fix» into a 404 by adding the tenant.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        SequentialIdService ids = new(Http(handler), Options());

        await ids.NextManyAsync(new SequentialIdModels.SchemaBatchNextIdRequest());

        Assert.Equal("/sequential-id/sequenceSchemaBatch/nextIds", Uri(handler));
        Assert.False(IsRepeatable(handler));
    }

    // ---------- IAM ----------

    [Fact]
    public async Task Adding_a_member_by_body_and_by_address_are_different_calls()
    {
        // The POST creates an assignment each time; the PUT is at the member's
        // own address and repeating it changes nothing. Making them overloads
        // would have hidden that — and the analyzer forbids it anyway.
        StubHttpMessageHandler post = new(HttpStatusCode.Created, "{}");
        StubHttpMessageHandler put = new(HttpStatusCode.NoContent, string.Empty);

        await new IamService(Http(post), Options()).Groups
            .AddMemberAsync("g1", new IamModels.AssignmentCreateRequest());
        await new IamService(Http(put), Options()).Groups
            .AssignMemberAsync("g1", "CUSTOMER", "u1");

        Assert.Equal(HttpMethod.Post, post.RequestMethods[0]);
        Assert.Equal("/iam/acme/groups/g1/users", Uri(post));
        Assert.Equal(HttpMethod.Put, put.RequestMethods[0]);
        Assert.Equal("/iam/acme/groups/g1/users/CUSTOMER/u1", Uri(put));
    }

    [Fact]
    public async Task Removing_a_member_carries_no_user_type()
    {
        // Emporix asymmetry: adding needs the type, removing does not. Adding
        // one here would 404.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        IamService iam = new(Http(handler), Options());

        await iam.Groups.RemoveMemberAsync("g1", "u1");

        Assert.Equal("/iam/acme/groups/g1/users/u1", Uri(handler));
    }

    [Fact]
    public async Task Only_deleting_a_group_with_its_members_sends_the_force_flag()
    {
        // Without forceDelete Emporix refuses a group that still has members,
        // so the flag is what separates the two calls.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        IamService iam = new(Http(handler), Options());

        await iam.Groups.DeleteAsync("g/1");
        await iam.Groups.DeleteWithMembersAsync("g/1");

        Assert.Equal(HttpMethod.Delete, handler.RequestMethods[0]);
        Assert.Equal("/iam/acme/groups/g%2F1", Uri(handler, 0));
        Assert.Equal(HttpMethod.Delete, handler.RequestMethods[1]);
        Assert.Equal("/iam/acme/groups/g%2F1?forceDelete=true", Uri(handler, 1));
    }

    [Fact]
    public async Task A_group_replace_keeps_restrictions_unless_the_caller_sends_a_list()
    {
        // Emporix keeps the stored customInstanceRestrictions when the field is
        // missing or null, removes them for an empty list and replaces them for
        // a non-empty one. A replace that sent [] by default would wipe every
        // group's restrictions; one that could not send [] could never clear
        // them. Each condition is a JsonElement, as the specification declares
        // a union of an «in» and an «is» shape, so both must reach the wire.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        IamService iam = new(Http(handler), Options());

        using JsonDocument fixedValues = JsonDocument.Parse(
            """{"field":"mixins.document.companyCode","in":["0101","0102"]}""");
        using JsonDocument dynamicValue = JsonDocument.Parse(
            """{"field":"mixins.document.approverId","is":"CURRENT_USER"}""");

        await iam.Groups.ReplaceAsync("g1", new IamModels.GroupUpdateRequest());
        await iam.Groups.ReplaceAsync("g1", new IamModels.GroupUpdateRequest
        {
            CustomInstanceRestrictions = [],
        });
        await iam.Groups.ReplaceAsync("g1", new IamModels.GroupUpdateRequest
        {
            CustomInstanceRestrictions =
            [
                new IamModels.CustomInstanceRestriction
                {
                    Type = "DOCUMENT",
                    AnyOf =
                    [
                        new IamModels.AnyOf { AllOf = [fixedValues.RootElement] },
                        new IamModels.AnyOf { AllOf = [dynamicValue.RootElement] },
                    ],
                },
            ],
        });

        Assert.Equal(HttpMethod.Put, handler.RequestMethods[2]);
        Assert.Equal("/iam/acme/groups/g1", Uri(handler, 2));

        using JsonDocument untouched = JsonDocument.Parse(handler.RequestBodies[0]);
        Assert.False(untouched.RootElement.TryGetProperty("customInstanceRestrictions", out _));

        using JsonDocument cleared = JsonDocument.Parse(handler.RequestBodies[1]);
        JsonElement none = cleared.RootElement.GetProperty("customInstanceRestrictions");
        Assert.Equal(JsonValueKind.Array, none.ValueKind);
        Assert.Equal(0, none.GetArrayLength());

        using JsonDocument restricted = JsonDocument.Parse(handler.RequestBodies[2]);
        JsonElement restriction = restricted.RootElement.GetProperty("customInstanceRestrictions")[0];
        Assert.Equal("DOCUMENT", restriction.GetProperty("type").GetString());
        JsonElement sets = restriction.GetProperty("anyOf");
        Assert.Equal(2, sets.GetArrayLength());
        Assert.Equal(
            "0102",
            sets[0].GetProperty("allOf")[0].GetProperty("in")[1].GetString());
        Assert.Equal(
            "CURRENT_USER",
            sets[1].GetProperty("allOf")[0].GetProperty("is").GetString());
    }

    // ---------- Webhook failed messages and jobs ----------

    [Fact]
    public async Task The_failed_message_list_sends_only_the_filters_the_caller_chose()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """[{"id":"m1","targetType":"ENTRY","configCode":"orders","failedAt":"2026-11-20T10:00:00Z"}]""");
        WebhookService webhooks = new(Http(handler), Options());

        PaginatedItems<WebhookModels.FailedMessage> page = await webhooks.FailedMessages.ListAsync();
        await webhooks.FailedMessages.ListAsync(
            query: "configCode:orders", sort: "failedAt:asc", pageNumber: 2, pageSize: 10, includeTotalCount: true);

        Assert.Equal("/webhook/acme/failed-messages?pageNumber=1&pageSize=60", Uri(handler, 0));
        Assert.Null(handler.HeaderAt(0, "X-Total-Count"));
        Assert.Equal(
            "/webhook/acme/failed-messages?pageNumber=2&pageSize=10&q=configCode%3Aorders&sort=failedAt%3Aasc",
            Uri(handler, 1));
        Assert.Equal("true", handler.HeaderAt(1, "X-Total-Count"));
        Assert.Equal(WebhookModels.DeliveryTargetType.ENTRY, page.Items.Single().TargetType);
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task Resending_and_restarting_are_never_repeated_and_a_restart_without_selection_takes_all()
    {
        // Both hand events to someone else's endpoint. An empty body is how
        // Emporix spells «every stored message» for a restart.
        StubHttpMessageHandler resend = new(HttpStatusCode.Accepted, string.Empty);
        StubHttpMessageHandler restart = new(HttpStatusCode.Accepted, """{"id":"job-1"}""");

        await new WebhookService(Http(resend), Options()).FailedMessages.ResendAsync("m/1");
        WebhookModels.JobId? job =
            await new WebhookService(Http(restart), Options()).FailedMessages.RestartAsync();

        Assert.Equal(HttpMethod.Post, resend.RequestMethods[0]);
        Assert.Equal("/webhook/acme/failed-messages/m%2F1/resend", Uri(resend));
        Assert.False(IsRepeatable(resend));
        Assert.Equal("/webhook/acme/failed-messages/restart", Uri(restart));
        Assert.Equal("{}", restart.RequestBodies[0]);
        Assert.False(IsRepeatable(restart));
        Assert.Equal("job-1", job!.Id);
    }

    [Fact]
    public async Task Deleting_by_selection_refuses_one_that_would_select_everything()
    {
        // Emporix deletes every stored message for an empty selection. A filter
        // that came out blank must not get there; DeleteAllAsync says it by name.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        WebhookFailedMessageOperations failed = new WebhookService(Http(handler), Options()).FailedMessages;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            failed.DeleteMatchingAsync(new WebhookModels.FailedMessageSelection()));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            failed.DeleteMatchingAsync(new WebhookModels.FailedMessageSelection { ConfigCode = " ", Ids = [] }));
        Assert.Equal(0, handler.CallCount);

        await failed.DeleteMatchingAsync(new WebhookModels.FailedMessageSelection { EventType = "product.created" });
        await failed.DeleteAllAsync();

        Assert.Equal("/webhook/acme/failed-messages/delete", Uri(handler, 0));
        Assert.Equal("""{"eventType":"product.created"}""", handler.RequestBodies[0]);
        Assert.Equal("/webhook/acme/failed-messages/delete", Uri(handler, 1));
        Assert.Equal("{}", handler.RequestBodies[1]);
        Assert.False(IsRepeatable(handler));
    }

    [Fact]
    public async Task A_restart_job_is_read_by_id_and_repeatably()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """{"id":"job-1","type":"failed_message_restart","status":"in_progress","republished":3,"skipped":1}""");

        WebhookModels.Job? job = await new WebhookService(Http(handler), Options()).Jobs.GetAsync("job-1");

        Assert.Equal("/webhook/acme/jobs/job-1", Uri(handler));
        Assert.Equal(WebhookModels.JobStatus.In_progress, job!.Status);
        Assert.Equal(3, job.Republished);
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task The_me_calls_are_their_own_endpoints()
    {
        // Not «users/{id}» with the caller's id — Emporix resolves the token,
        // which is how an application reads its own scopes without knowing its
        // user id.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        IamService iam = new(Http(handler), Options());

        await iam.Users.ListMyScopesAsync(AuthContext.Customer("token"));

        Assert.Equal("/iam/acme/users/me/scopes", Uri(handler));
    }

    // ---------- Configuration ----------

    [Fact]
    public async Task Tenant_and_client_configuration_are_different_scopes()
    {
        // A client value overrides the tenant's for that client only. Writing to
        // the wrong scope changes the setting for everybody.
        StubHttpMessageHandler tenant = new(HttpStatusCode.OK, "[]");
        StubHttpMessageHandler client = new(HttpStatusCode.OK, "[]");

        await new ConfigurationService(Http(tenant), Options()).ListAsync();
        await new ConfigurationService(Http(client), Options()).ForClient("storefront").ListAsync();

        Assert.Equal("/configuration/acme/configurations", Uri(tenant));
        Assert.Equal("/configuration/acme/clients/storefront/configurations", Uri(client));
    }

    [Theory]
    [InlineData("""{"enabled":true,"limit":5}""")]
    [InlineData("""[{"code":"a"},{"code":"b"}]""")]
    public async Task A_configuration_value_can_be_an_object_or_an_array(string json)
    {
        // The specification allows an object, a string, an array of objects or a
        // boolean. Generated as «object», the value could only be written when
        // its runtime type happened to be registered with the serializer
        // context, and neither of these ever was.
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, string.Empty);

        await new ConfigurationService(Http(handler), Options()).CreateAsync(
            new ConfigurationModels.BaseConfiguration
            {
                Key = "storefront.banner",
                Value = JsonDocument.Parse(json).RootElement.Clone(),
            });

        using JsonDocument body = JsonDocument.Parse(handler.RequestBodies[0]);
        Assert.Equal(json, body.RootElement.GetProperty("value").GetRawText());
    }

    // ---------- Session context ----------

    [Fact]
    public async Task Reading_someone_elses_session_is_a_different_endpoint()
    {
        StubHttpMessageHandler mine = new(HttpStatusCode.OK, "{}");
        StubHttpMessageHandler theirs = new(HttpStatusCode.OK, "{}");

        await new SessionContextService(Http(mine), Options())
            .GetMineAsync(AuthContext.Customer("token"));
        await new SessionContextService(Http(theirs), Options()).GetAsync("s1");

        Assert.Equal("/session-context/acme/me/context", Uri(mine));
        Assert.Equal("/session-context/acme/context/s1", Uri(theirs));
    }

    // ---------- Units ----------

    [Fact]
    public async Task Unit_conversion_is_a_put_that_may_be_retried()
    {
        // Emporix models the conversion as a command, so the verb looks like a
        // write. It computes and changes nothing.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        UnitService units = new(Http(handler), Options());

        await units.ConvertAsync(new UnitHandlingServiceModels.ConversionPayload());

        Assert.Equal(HttpMethod.Put, handler.RequestMethods[0]);
        Assert.Equal("/unit-handling/acme/units/convert-unit-commands", Uri(handler));
        Assert.True(IsRepeatable(handler));
    }

    // ---------- Schemas and custom entities ----------

    [Fact]
    public async Task Custom_instances_hang_off_their_type()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        SchemaService schemas = new(Http(handler), Options());

        await schemas.InstancesOf("recipe").GetAsync("r1");

        Assert.Equal("/schema/acme/custom-entities/recipe/instances/r1", Uri(handler));
    }

    [Fact]
    public async Task Searching_custom_instances_only_reads()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        SchemaService schemas = new(Http(handler), Options());

        await schemas.InstancesOf("recipe").SearchAsync(JsonDocument.Parse("{}").RootElement);

        Assert.Equal("/schema/acme/custom-entities/recipe/instances/search", Uri(handler));
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task A_page_of_a_custom_instance_search_names_page_size_and_sort_in_the_address()
    {
        // The filter travels in the body and the rest in the address. A live call
        // showed that Emporix sorts by an attribute of a mixin too.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        CustomInstanceOperations recipes = new SchemaService(Http(handler), Options()).InstancesOf("recipe");

        await recipes.SearchPageAsync(
            "mixins.recipe.author:(a1,a2)",
            new CustomInstancePageOptions { PageNumber = 3, PageSize = 20, Sort = "mixins.recipe.createdOn:desc" });

        Uri address = Assert.Single(handler.RequestUris);
        Assert.Equal(HttpMethod.Post, Assert.Single(handler.RequestMethods));
        Assert.Equal("/schema/acme/custom-entities/recipe/instances/search", address.AbsolutePath);
        Assert.Equal("?pageNumber=3&pageSize=20&sort=mixins.recipe.createdOn:desc", System.Uri.UnescapeDataString(address.Query));
        Assert.Equal("""{"q":"mixins.recipe.author:(a1,a2)"}""", Assert.Single(handler.RequestBodies));
        Assert.Equal("*", handler.LastHeader("Accept-Language"));
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task A_custom_instance_search_leaves_out_what_the_caller_did_not_ask_for()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        SchemaService schemas = new(Http(handler), Options());

        PaginatedItems<JsonElement> page = await schemas.InstancesOf("recipe").SearchPageAsync("id:r1");

        Assert.Equal("?pageNumber=1&pageSize=60", Assert.Single(handler.RequestUris).Query);
        Assert.Null(handler.LastHeader("X-Total-Count"));
        Assert.Empty(page.Items);
        Assert.Null(page.TotalCount);
        Assert.False(page.HasNextPage);
    }

    [Fact]
    public async Task A_custom_instance_search_reports_the_total_and_whether_more_follow()
    {
        // Without a page, the search stops after sixty records and nothing says so.
        StubHttpMessageHandler handler = new((_, call) =>
        {
            HttpResponseMessage response = StubHttpMessageHandler.Json(
                HttpStatusCode.OK, call == 1 ? """[{"id":"r1"},{"id":"r2"}]""" : """[{"id":"r3"}]""");
            response.Headers.Add("X-Total-Count", "3");
            return response;
        });
        CustomInstanceOperations recipes = new SchemaService(Http(handler), Options()).InstancesOf("recipe");

        PaginatedItems<JsonElement> first = await recipes.SearchPageAsync(
            "id:(r1,r2,r3)", new CustomInstancePageOptions { PageSize = 2, IncludeTotalCount = true });
        PaginatedItems<JsonElement> last = await recipes.SearchPageAsync(
            "id:(r1,r2,r3)", new CustomInstancePageOptions { PageNumber = 2, PageSize = 2, IncludeTotalCount = true });

        Assert.Equal("true", handler.HeaderAt(0, "X-Total-Count"));
        Assert.Equal("*", handler.HeaderAt(0, "Accept-Language"));
        Assert.Equal(["r1", "r2"], first.Items.Select(item => item.GetProperty("id").GetString()));
        Assert.Equal(3, first.TotalCount);
        Assert.True(first.HasNextPage);
        Assert.Equal("r3", Assert.Single(last.Items).GetProperty("id").GetString());
        Assert.False(last.HasNextPage);
    }

    [Theory]
    [InlineData("", 1, 60)]
    [InlineData("id:r1", 0, 60)]
    [InlineData("id:r1", 1, 0)]
    public async Task A_custom_instance_search_refuses_an_empty_filter_and_an_impossible_page(string query, int page, int size)
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        SchemaService schemas = new(Http(handler), Options());

        await Assert.ThrowsAnyAsync<ArgumentException>(() => schemas.InstancesOf("recipe").SearchPageAsync(
            query, new CustomInstancePageOptions { PageNumber = page, PageSize = size }));

        Assert.Equal(0, handler.CallCount);
    }

    [Theory]
    [InlineData(null, "*")]
    [InlineData("en", null)]
    public async Task Reading_custom_instances_asks_for_every_language_unless_one_is_configured(
        string? configured,
        string? expected)
    {
        // Found by a live call: without the header Emporix keeps the tenant's
        // default language only, although its documentation says it keeps all. A
        // configured language is left to the authentication handler, which skips a
        // request that already names one.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        IOptions<EmporixOptions> options = Options();
        options.Value.Credentials.Storefront = new EmporixStorefrontCredentials
        {
            ClientId = "public",
            Context = new EmporixStorefrontContext { Language = configured },
        };
        CustomInstanceOperations recipes = new SchemaService(Http(handler), options).InstancesOf("recipe");

        await recipes.ListAsync();
        Assert.Equal(expected, handler.LastHeader("Accept-Language"));

        await recipes.GetAsync("r1");
        Assert.Equal(expected, handler.LastHeader("Accept-Language"));

        await recipes.SearchAsync(JsonDocument.Parse("{}").RootElement);
        Assert.Equal(expected, handler.LastHeader("Accept-Language"));
    }

    [Fact]
    public async Task Writing_a_custom_instance_declares_every_language()
    {
        // Found by a live call: without the header Emporix accepts the tenant's
        // default language only, and a patch of any field fails with 400 too once
        // the stored name has another language.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        CustomInstanceOperations recipes = new SchemaService(Http(handler), Options()).InstancesOf("recipe");
        JsonElement recipe = JsonDocument.Parse("""{"name":{"de":"Suppe","en":"Soup"}}""").RootElement;
        SchemaModels.PatchOperation operation = new() { Op = SchemaModels.PatchOperationOp.Remove, Path = "/mixins/recipe/note" };

        await recipes.CreateAsync(recipe);
        Assert.Equal("*", ContentLanguage(handler));

        await recipes.ReplaceAsync("r1", recipe);
        Assert.Equal("*", ContentLanguage(handler));

        await recipes.UpdateAsync("r1", [operation]);
        Assert.Equal("*", ContentLanguage(handler));
    }

    [Fact]
    public async Task Storing_several_custom_instances_declares_every_language()
    {
        // Found by a live call: the header is missing in the specification, but
        // without it Emporix refuses every record whose name has a second language.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        CustomInstanceOperations recipes = new SchemaService(Http(handler), Options()).InstancesOf("recipe");
        JsonElement soups = JsonDocument.Parse("""[{"id":"r1","name":{"de":"Suppe","en":"Soup"}}]""").RootElement;

        await recipes.CreateManyAsync(soups);
        Assert.Equal("*", ContentLanguage(handler));

        await recipes.ReplaceManyAsync(soups);
        Assert.Equal("*", ContentLanguage(handler));

        await recipes.DeleteManyAsync(soups);
        Assert.Null(ContentLanguage(handler));
    }

    [Fact]
    public async Task Changing_several_custom_instances_declares_every_language()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        SchemaService schemas = new(Http(handler), Options());

        await schemas.InstancesOf("recipe").UpdateManyAsync(new SchemaModels.BulkPatchCustomInstanceRequest());

        Assert.Equal("*", ContentLanguage(handler));
    }

    [Fact]
    public async Task Exporting_reads_and_importing_writes()
    {
        // The two look alike and are not: an export can be retried, an import
        // writes the data a second time.
        StubHttpMessageHandler export = new(HttpStatusCode.OK, "{}");
        StubHttpMessageHandler import = new(HttpStatusCode.OK, "{}");

        await new SchemaService(Http(export), Options())
            .ExportAsync(new SchemaModels.ExportImportRequest());
        await new SchemaService(Http(import), Options())
            .ImportAsync(new SchemaModels.ExportImportRequest());

        Assert.True(IsRepeatable(export));
        Assert.False(IsRepeatable(import));
    }

    // ---------- Sites, vendors, currencies, countries ----------

    [Fact]
    public async Task The_short_site_list_is_its_own_endpoint()
    {
        // The codes alone. Fetching the full list to render a switcher pulls
        // every site's whole configuration.
        StubHttpMessageHandler full = new(HttpStatusCode.OK, "[]");
        StubHttpMessageHandler brief = new(HttpStatusCode.OK, "[]");

        await new SiteService(Http(full), Options()).ListAsync();
        await new SiteService(Http(brief), Options()).ListShortAsync();

        Assert.Equal("/site/acme/sites", Uri(full));
        Assert.Equal("/site/acme/siteslist", Uri(brief));
    }

    [Fact]
    public async Task Site_mixins_hang_off_the_site()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        SiteService sites = new(Http(handler), Options());

        await sites.MixinsOf("main").GetAsync("theme");

        Assert.Equal("/site/acme/sites/main/mixins/theme", Uri(handler));
    }

    [Fact]
    public async Task Vendor_locations_are_tenant_level_not_nested()
    {
        // Not /vendors/{id}/locations — filtering by vendor goes through the
        // query, and assuming otherwise is a 404.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        VendorService vendors = new(Http(handler), Options());

        await vendors.ListLocationsAsync();

        Assert.StartsWith("/vendor/acme/locations", Uri(handler), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_country_can_only_be_switched_not_created()
    {
        // The list is Emporix's; a tenant chooses from it. There is no create,
        // and that is the API rather than an omission here.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CountryService countries = new(Http(handler), Options());

        await countries.UpdateAsync("CH", new CountryServiceModels.CountryUpdate());

        Assert.Equal(HttpMethod.Patch, handler.RequestMethods[0]);
        Assert.Equal("/country/acme/countries/CH", Uri(handler));
    }

    [Fact]
    public async Task Reads_that_a_storefront_makes_default_to_anonymous()
    {
        // Sites, currencies, countries and units are read by a browser before
        // anyone signs in. Defaulting them to a service token would need
        // credentials a storefront does not have.
        foreach (Func<EmporixHttpClient, IOptions<EmporixOptions>, Task> call in new Func<EmporixHttpClient, IOptions<EmporixOptions>, Task>[]
        {
            (h, o) => new SiteService(h, o).ListAsync(),
            (h, o) => new CurrencyService(h, o).ListAsync(),
            (h, o) => new CountryService(h, o).ListAsync(),
            (h, o) => new UnitService(h, o).ListAsync(),
        })
        {
            StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
            await call(Http(handler), Options());

            handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
            Assert.Equal(AuthKind.Anonymous, auth.Kind);
        }
    }

    // ---------- Shared ----------

    [Fact]
    public async Task Empty_identifiers_are_rejected_everywhere()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new IamService(Http(handler), Options()).GetScopeAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new SchemaService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new SiteService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new VendorService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new CurrencyService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new CountryService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new WebhookService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new UnitService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new SequentialIdService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new ConfigurationService(Http(handler), Options()).GetAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new SessionContextService(Http(handler), Options()).GetAsync(""));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public void Every_new_service_hangs_off_the_client()
    {
        using EmporixClient client = new(new EmporixOptions
        {
            Tenant = "acme",
            Credentials = { Storefront = new EmporixStorefrontCredentials { ClientId = "x" } },
        });

        Assert.NotNull(client.Iam);
        Assert.NotNull(client.Schemas);
        Assert.NotNull(client.Sites);
        Assert.NotNull(client.Vendors);
        Assert.NotNull(client.Currencies);
        Assert.NotNull(client.Countries);
        Assert.NotNull(client.Webhooks);
        Assert.NotNull(client.Units);
        Assert.NotNull(client.SequentialIds);
        Assert.NotNull(client.Configuration);
        Assert.NotNull(client.SessionContext);
    }
}
