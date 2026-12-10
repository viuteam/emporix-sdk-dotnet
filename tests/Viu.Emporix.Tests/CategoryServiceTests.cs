using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Viu.Emporix.CategoryModels;
using Viu.Emporix.Mixins;

namespace Viu.Emporix.Tests;

public class CategoryServiceTests
{
    private static CategoryService Create(StubHttpMessageHandler handler)
    {
        IOptions<EmporixOptions> options = Options.Create(new EmporixOptions { Tenant = "acme" });

        return new CategoryService(new EmporixHttpClient(new HttpClient(handler), options), options);
    }

    private static string Uri(StubHttpMessageHandler handler, int index = 0)
        => handler.RequestUris[index].PathAndQuery;

    private static StubHttpMessageHandler Categories(params string[] ids)
        => new(
            HttpStatusCode.OK,
            "[" + string.Join(",", ids.Select(id => $$"""{"id":"{{id}}"}""")) + "]");

    [Fact]
    public async Task Get_addresses_the_tenant_scoped_path()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"cat1"}""");
        CategoryService categories = Create(handler);

        Category? category = await categories.GetAsync("cat1");

        Assert.Equal("/category/acme/categories/cat1", Uri(handler));
        Assert.Equal("cat1", category?.Id);
    }

    // Emporix answers 404 for an unpublished category unless the flag is sent.
    [Fact]
    public async Task Get_sends_show_unpublished_only_when_set()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"cat1"}""");
        CategoryService categories = Create(handler);

        await categories.GetAsync("cat1", showUnpublished: true);
        await categories.GetAsync("cat1", showUnpublished: false);

        Assert.Equal("/category/acme/categories/cat1?showUnpublished=true", Uri(handler, 0));
        Assert.Equal("/category/acme/categories/cat1?showUnpublished=false", Uri(handler, 1));
    }

    [Fact]
    public async Task Reads_default_to_an_anonymous_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"cat1"}""");
        CategoryService categories = Create(handler);

        await categories.GetAsync("cat1");

        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        Assert.Equal(AuthKind.Anonymous, auth.Kind);
    }

    [Fact]
    public async Task Writes_default_to_a_service_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"cat1"}""");
        CategoryService categories = Create(handler);

        await categories.CreateAsync(new CategoryCreateRequest());

        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        Assert.Equal(AuthKind.Service, auth.Kind);
    }

    // Emporix answers 400 to a create or replace that sets Published without
    // the publish flag, so the flag has to reach the query.
    [Fact]
    public async Task Creating_a_category_sends_publish_only_when_asked()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"cat1"}""");
        CategoryService categories = Create(handler);

        await categories.CreateAsync(new CategoryCreateRequest { Published = true }, publish: true);
        await categories.CreateAsync(new CategoryCreateRequest());

        Assert.Equal(HttpMethod.Post, handler.RequestMethods[0]);
        Assert.Equal("/category/acme/categories?publish=true", Uri(handler, 0));
        Assert.Equal("/category/acme/categories", Uri(handler, 1));
    }

    [Fact]
    public async Task Replacing_a_category_sends_publish_only_when_asked()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CategoryService categories = Create(handler);

        await categories.ReplaceAsync("cat1", new CategoryUpdateRequest { Published = false }, publish: false);
        await categories.ReplaceAsync("cat1", new CategoryUpdateRequest());

        Assert.Equal(HttpMethod.Put, handler.RequestMethods[0]);
        Assert.Equal("/category/acme/categories/cat1?publish=false", Uri(handler, 0));
        Assert.Equal("/category/acme/categories/cat1", Uri(handler, 1));
    }

    [Fact]
    public async Task Updating_a_category_sends_publish_only_when_asked()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CategoryService categories = Create(handler);

        await categories.UpdateAsync("cat1", new CategoryPartialUpdateRequest { Published = true }, publish: true);
        await categories.UpdateAsync("cat1", new CategoryPartialUpdateRequest());

        Assert.Equal(HttpMethod.Patch, handler.RequestMethods[0]);
        Assert.Equal("/category/acme/categories/cat1?publish=true", Uri(handler, 0));
        Assert.Equal("/category/acme/categories/cat1", Uri(handler, 1));
    }

    // 0.26.0 threw NotSupportedException before the request left: Mixins is
    // object, so the serializer resolves the JsonElement the writer produces by
    // its runtime type, and CategoryJsonContext had no metadata for it.
    [Fact]
    public async Task Updating_a_category_writes_the_mixins_from_a_writer()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CategoryService categories = Create(handler);
        MixinDescriptor<TestDeliveryMixin> delivery = new()
        {
            Key = "deliveryOptions",
            Entity = "CATEGORY",
            Url = "https://cdn.emporix.io/deliveryOptionsMixIn.v6.json",
            Version = 6,
            TypeInfo = TestMixinContext.Default.TestDeliveryMixin,
            Attributes = new Dictionary<string, string>(StringComparer.Ordinal) { ["Packaging"] = "packaging" },
        };
        MixinWriter writer = MixinWriter.Create().Set(delivery, new TestDeliveryMixin { Packaging = "Paper" });

        await categories.UpdateAsync("cat1", new CategoryPartialUpdateRequest
        {
            Mixins = writer.Values,
            Metadata = new MetadataUpdate { Version = 4, Mixins = writer.SchemaUrls },
        });

        using JsonDocument body = JsonDocument.Parse(handler.RequestBodies[0]);
        Assert.Equal(HttpMethod.Patch, handler.RequestMethods[0]);
        Assert.Equal(
            """{"deliveryOptions":{"packaging":"Paper"}}""",
            body.RootElement.GetProperty("mixins").GetRawText());
        Assert.Equal(4, body.RootElement.GetProperty("metadata").GetProperty("version").GetInt32());
        Assert.Equal(
            "https://cdn.emporix.io/deliveryOptionsMixIn.v6.json",
            body.RootElement.GetProperty("metadata").GetProperty("mixins").GetProperty("deliveryOptions").GetString());
    }

    // A localized attribute under languageSchemaVersion 1 is a list of
    // language and value pairs rather than a map. The SDK holds mixins as raw
    // JSON, so the list has to come back byte for byte when it is written again.
    [Fact]
    public async Task A_localized_mixin_in_the_list_format_survives_a_read_and_a_write()
    {
        const string mixins =
            """{"seo":{"title":[{"language":"de","value":"Schuhe"},{"language":"en","value":"Shoes"}]}}""";
        StubHttpMessageHandler handler = new((_, call) => call == 1
            ? StubHttpMessageHandler.Json(HttpStatusCode.OK, $$"""{"id":"cat1","mixins":{{mixins}}}""")
            : new HttpResponseMessage(HttpStatusCode.NoContent));
        CategoryService categories = Create(handler);

        Category? category = await categories.GetAsync("cat1");
        await categories.UpdateAsync("cat1", new CategoryPartialUpdateRequest { Mixins = category!.Mixins });

        Assert.Equal(mixins, Assert.IsType<JsonElement>(category.Mixins).GetRawText());
        using JsonDocument body = JsonDocument.Parse(handler.RequestBodies[1]);
        Assert.Equal(mixins, body.RootElement.GetProperty("mixins").GetRawText());
    }

    [Fact]
    public async Task The_tree_comes_from_the_tree_endpoint()
    {
        // /subcategories returns one level as a list; the tree lives under
        // /category-trees. Reading a list into a tree object yields nothing.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"root"}""");
        CategoryService categories = Create(handler);

        CategoryModels.CategoryTree? tree = await categories.GetTreeAsync("root");

        Assert.Equal("root", tree?.Id);
        Assert.Equal("/category/acme/category-trees/root", Uri(handler));
    }

    [Fact]
    public async Task Listing_trees_sends_only_the_filters_the_caller_chose()
    {
        StubHttpMessageHandler handler = Categories("root");
        CategoryService categories = Create(handler);

        await categories.ListTreesAsync();
        await categories.ListTreesAsync(
            type: CategoryCreateRequestType.CLASSIFICATION,
            categoryIds: ["c1", "c 2"],
            showUnpublished: true);

        Assert.Equal("/category/acme/category-trees", Uri(handler, 0));
        Assert.Equal(
            "/category/acme/category-trees?type=CLASSIFICATION&categoryIds=c1&categoryIds=c%202&showUnpublished=true",
            Uri(handler, 1));
    }

    [Fact]
    public async Task Listing_trees_by_no_category_sends_nothing()
    {
        StubHttpMessageHandler handler = Categories("root");

        IReadOnlyList<CategoryModels.CategoryTree> trees = await Create(handler).ListTreesAsync(categoryIds: []);

        Assert.Empty(trees);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Searching_trees_sends_show_unpublished_only_when_set()
    {
        StubHttpMessageHandler handler = Categories("root");
        CategoryService categories = Create(handler);

        await categories.SearchTreesAsync(["c1"]);
        await categories.SearchTreesAsync(["c1"], showUnpublished: false);

        Assert.Equal("/category/acme/category-trees/search", Uri(handler, 0));
        Assert.Equal("/category/acme/category-trees/search?showUnpublished=false", Uri(handler, 1));
    }

    // Every read the specification gives the flag carries it, the helpers that
    // wrap those reads pass it through, and nothing sends it unasked.
    [Fact]
    public async Task Reads_send_show_unpublished_only_when_set()
    {
        StubHttpMessageHandler handler = new((request, _) => StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            request.RequestUri!.AbsolutePath.Contains("/category-trees/", StringComparison.Ordinal)
                ? """{"id":"root"}"""
                : """[{"id":"c1"}]"""));
        CategoryService categories = Create(handler);

        await categories.ListAsync(new CategoryPageOptions { ShowUnpublished = true });
        await categories.SearchAsync("code:x", new CategoryPageOptions { ShowUnpublished = false });
        await foreach (Category _ in categories.ListAllAsync(showUnpublished: true))
        {
        }

        await categories.SearchByQueryAsync("code:x", showUnpublished: true);
        await categories.GetManyByIdAsync(["c1"], showUnpublished: true);
        await categories.ListSubcategoriesAsync("c1", showUnpublished: true);
        await categories.ListParentsAsync("c1", showUnpublished: true);
        await categories.GetTreeAsync("root", showUnpublished: true);
        await categories.Assignments.ListAsync("c1", showUnpublished: true);
        await categories.Assignments.ListAssignedIdsAsync(
            "c1", CategoryAssignmentRefQueryDocumentType.PRODUCT, showUnpublished: true);
        await categories.Assignments.ListCategoriesByReferenceAsync("p1", showUnpublished: true);
        await categories.ListParentsAsync("c1");

        Assert.Equal(
            [
                "/category/acme/categories?pageNumber=1&pageSize=60&showUnpublished=true",
                "/category/acme/categories?pageNumber=1&pageSize=60&q=code%3Ax&showUnpublished=false",
                "/category/acme/categories?pageNumber=1&pageSize=60&showUnpublished=true",
                "/category/acme/categories/search?pageNumber=1&pageSize=60&showUnpublished=true",
                "/category/acme/categories/search?pageNumber=1&pageSize=1&showUnpublished=true",
                "/category/acme/categories/c1/subcategories?showUnpublished=true",
                "/category/acme/categories/c1/parents?showUnpublished=true",
                "/category/acme/category-trees/root?showUnpublished=true",
                "/category/acme/categories/c1/assignments?showUnpublished=true",
                "/category/acme/categories/c1/assignments?showUnpublished=true",
                "/category/acme/assignments/references/p1?showUnpublished=true",
                "/category/acme/categories/c1/parents",
            ],
            handler.RequestUris.Select(uri => uri.PathAndQuery));
    }

    // The flag only shapes the tree Emporix answers with, so the call returns it.
    [Fact]
    public async Task Rebuilding_a_tree_returns_the_rebuilt_tree()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"root"}""");

        CategoryTree? tree = await Create(handler).RebuildTreeAsync("root", showUnpublished: true);

        Assert.Equal("root", tree?.Id);
        Assert.Equal("/category/acme/category-trees/root/rebuild?showUnpublished=true", Uri(handler));
    }

    [Fact]
    public async Task Subcategories_are_one_level_down()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"child"}]""");
        CategoryService categories = Create(handler);

        IReadOnlyList<CategoryModels.Category> children =
            await categories.ListSubcategoriesAsync("root");

        Assert.Single(children);
        Assert.Equal("/category/acme/categories/root/subcategories", Uri(handler));
    }

    [Fact]
    public async Task Fetching_many_by_id_builds_a_query_and_splits_it()
    {
        // There is no fetch-by-id-list endpoint, so the ids become an id:(…)
        // query — which has to be chunked or it outgrows what search accepts.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"c1"}]""");
        CategoryService categories = Create(handler);

        string[] ids = [.. Enumerable.Range(1, 250).Select(i => $"c{i}")];

        await categories.GetManyByIdAsync(ids, chunkSize: 100);

        Assert.Equal(3, handler.CallCount);
        Assert.Contains("id:(c1,c2", handler.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_reverse_lookup_asks_by_reference()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"c1"}]""");
        CategoryService categories = Create(handler);

        await categories.Assignments.ListCategoriesByReferenceAsync("p1");

        Assert.Equal("/category/acme/assignments/references/p1", Uri(handler));
    }

    [Fact]
    public async Task Listing_pages_with_the_specification_default()
    {
        StubHttpMessageHandler handler = Categories("cat1");
        CategoryService categories = Create(handler);

        await categories.ListAsync();

        Assert.Contains("pageSize=60", Uri(handler), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Walking_every_category_follows_the_pages()
    {
        StubHttpMessageHandler handler = new((request, _) =>
        {
            bool firstPage = request.RequestUri!.Query.Contains("pageNumber=1", StringComparison.Ordinal);

            return StubHttpMessageHandler.Json(
                HttpStatusCode.OK,
                firstPage ? """[{"id":"c1"},{"id":"c2"}]""" : """[{"id":"c3"}]""");
        });
        CategoryService categories = Create(handler);

        List<string?> ids = [];
        await foreach (Category category in categories.ListAllAsync(pageSize: 2))
        {
            ids.Add(category.Id);
        }

        Assert.Equal(["c1", "c2", "c3"], ids);
    }

    // ---------- Assignments ----------

    [Fact]
    public async Task Assignments_live_under_the_category_path()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"a1"}]""");
        CategoryService categories = Create(handler);

        IReadOnlyList<CategoryAssignment> assignments = await categories.Assignments.ListAsync("cat1");

        Assert.Single(assignments);
        Assert.Equal("/category/acme/categories/cat1/assignments", Uri(handler));
    }

    [Fact]
    public async Task Assignment_reads_are_anonymous_and_writes_are_service()
    {
        StubHttpMessageHandler read = new(HttpStatusCode.OK, "[]");
        await Create(read).Assignments.ListAsync("cat1");
        read.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext readAuth);
        Assert.Equal(AuthKind.Anonymous, readAuth.Kind);

        StubHttpMessageHandler write = new(HttpStatusCode.Created, string.Empty);
        await Create(write).Assignments.CreateAsync("cat1", new CategoryAssignment());
        write.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext writeAuth);
        Assert.Equal(AuthKind.Service, writeAuth.Kind);
    }

    [Fact]
    public async Task Deleting_an_assignment_addresses_it_by_id()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CategoryService categories = Create(handler);

        await categories.Assignments.DeleteAsync("cat1", "a1");

        Assert.Equal("/category/acme/categories/cat1/assignments/a1", Uri(handler));
    }

    [Fact]
    public async Task Assignment_listing_returns_an_empty_list_rather_than_null()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, string.Empty);
        CategoryService categories = Create(handler);

        Assert.Empty(await categories.Assignments.ListAsync("cat1"));
    }

    [Fact]
    public async Task Empty_identifiers_are_rejected()
    {
        StubHttpMessageHandler handler = Categories();
        CategoryService categories = Create(handler);

        await Assert.ThrowsAsync<ArgumentException>(async () => await categories.GetAsync(" "));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await categories.Assignments.ListAsync(""));
        Assert.Equal(0, handler.CallCount);
    }
}
