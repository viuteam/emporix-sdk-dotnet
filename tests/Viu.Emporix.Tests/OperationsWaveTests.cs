using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Viu.Emporix.Tests;

/// <summary>
/// The operational services: imports, indexing, shopping lists, reward points,
/// AI, the RAG indexer and cloud functions.
/// </summary>
/// <remarks>
/// Aimed at the places where these differ from the rest of the API rather than
/// where they agree with it: a service that pages from zero, one that leaves the
/// tenant out of the address, and the calls that must never be retried because
/// they move points or start work.
/// </remarks>
public class OperationsWaveTests
{
    private static IOptions<EmporixOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new EmporixOptions { Tenant = "acme" });

    private static EmporixHttpClient Http(StubHttpMessageHandler handler)
        => new(new HttpClient(handler), Options());

    private static string Uri(StubHttpMessageHandler handler, int index = 0)
        => handler.RequestUris[index].PathAndQuery;

    private static bool IsRepeatable(StubHttpMessageHandler handler)
        => handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Idempotent, out bool v) && v;

    // The stub sits where the network is, below the authentication handler, so
    // no token has been fetched yet. What a service decides is the auth context
    // it attaches, and that is what these tests read.
    private static AuthContext Auth(StubHttpMessageHandler handler)
    {
        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        return auth;
    }

    // ---------- Imports ----------

    [Fact]
    public async Task The_import_tool_pages_from_zero_and_spells_its_parameters_differently()
    {
        // Every other service in the SDK sends pageNumber/pageSize counting from
        // one. Copying that here silently skips the first page.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        ImportService imports = new(Http(handler), Options());

        await imports.ListRunsAsync("cfg-1");

        Assert.Equal("/importtool/acme/configs/cfg-1/runs?page=0&size=20", Uri(handler));
    }

    [Fact]
    public async Task Starting_and_retrying_an_import_are_never_repeatable()
    {
        // A retried start imports the same source twice, and the SDK cannot know
        // whether the target tolerates that.
        StubHttpMessageHandler start = new(HttpStatusCode.OK, "{}");
        StubHttpMessageHandler retry = new(HttpStatusCode.OK, "{}");

        await new ImportService(Http(start), Options()).StartRunAsync("cfg-1");
        await new ImportService(Http(retry), Options()).RetryRunAsync("run-1");

        Assert.False(IsRepeatable(start));
        Assert.False(IsRepeatable(retry));
    }

    [Fact]
    public async Task Cancelling_a_run_sends_force_only_when_the_caller_chose_it()
    {
        // A RESUMABLE run stops only with force=true; without it Emporix answers 409.
        StubHttpMessageHandler handler = new(HttpStatusCode.Accepted, "{}");
        ImportService imports = new(Http(handler), Options());

        await imports.CancelRunAsync("run-1");
        await imports.CancelRunAsync("run-1", force: true);

        Assert.Equal("/importtool/acme/runs/run-1/cancel", Uri(handler, 0));
        Assert.Equal("/importtool/acme/runs/run-1/cancel?force=true", Uri(handler, 1));
    }

    [Fact]
    public async Task The_documented_wait_outlasts_a_queued_and_a_resumable_run()
    {
        // The predicate the README and GetRunAsync show. QUEUED and RESUMABLE are
        // not final; an earlier version stopped at the first poll of a queued run.
        string[] states = ["QUEUED", "RUNNING", "RESUMABLE", "SUCCEEDED"];
        int calls = 0;
        StubHttpMessageHandler handler = new((_, _) => StubHttpMessageHandler.Json(
            HttpStatusCode.OK, $$$"""{"run":{"id":"3fa85f64-5717-4562-b3fc-2c963f66afa6","status":"{{{states[calls++]}}}"}}"""));
        ImportService imports = new(Http(handler), Options());

        ImportServiceModels.RunDetail? run = await EmporixPolling.WaitForAsync(
            poll: ct => imports.GetRunAsync("run-1", cancellationToken: ct),
            isComplete: r => r?.Run?.Status is not
                (ImportServiceModels.ImportRunStatus.QUEUED
                or ImportServiceModels.ImportRunStatus.RUNNING
                or ImportServiceModels.ImportRunStatus.RESUMABLE),
            new EmporixPollingOptions
            {
                InitialInterval = TimeSpan.FromMilliseconds(1),
                MaximumInterval = TimeSpan.FromMilliseconds(1),
            });

        Assert.Equal(4, calls);
        Assert.Equal(ImportServiceModels.ImportRunStatus.SUCCEEDED, run?.Run?.Status);
    }

    [Fact]
    public async Task Starting_an_import_sends_only_the_options_that_were_set()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        ImportService imports = new(Http(handler), Options());

        await imports.StartRunAsync("cfg-1", ImportServiceModels.BodyMode.FULL, dryRun: true);

        Assert.Equal("""{"mode":"FULL","dryRun":true}""", handler.RequestBodies[0]);
    }

    [Fact]
    public async Task Starting_an_import_for_some_streams_sends_their_ids()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        ImportService imports = new(Http(handler), Options());
        Guid stream = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

        await imports.StartRunAsync(
            "cfg-1",
            dryRun: true,
            streamIds: [stream],
            mappings: ImportServiceModels.BodyMappings.Draft);

        Assert.Equal(
            """{"dryRun":true,"mappings":"draft","streamIds":["7c9e6679-7425-40de-944b-e07fc1f90ae7"]}""",
            handler.RequestBodies[0]);
    }

    [Fact]
    public async Task An_empty_stream_list_is_refused_before_the_call()
    {
        // Emporix rejects an empty list; it does not read it as «every stream».
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        ImportService imports = new(Http(handler), Options());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await imports.StartRunAsync("cfg-1", streamIds: []));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task The_stream_order_is_read_per_configuration()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """{"order":["vendor","purchaseOrder"],"prereqs":{"vendor":[],"purchaseOrder":["vendor"]}}""");
        ImportService imports = new(Http(handler), Options());

        ImportServiceModels.StreamOrder? order = await imports.GetStreamOrderAsync("cfg-1");

        Assert.Equal("/importtool/acme/configs/cfg-1/stream-order", Uri(handler));
        Assert.Equal(["vendor", "purchaseOrder"], order!.Order);
        Assert.Equal(["vendor"], order.Prereqs!["purchaseOrder"]);
    }

    [Fact]
    public async Task Run_diagnostics_send_only_the_filters_that_were_set()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        ImportService imports = new(Http(handler), Options());
        Guid stream = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

        await imports.ListRunDiagnosticsAsync("run-1");
        await imports.ListRunDiagnosticsAsync(
            "run-1",
            stream,
            ImportServiceModels.DiagnosticRecordKind.REPEATED_KEY,
            limit: 10);

        Assert.Equal("/importtool/acme/runs/run-1/diagnostics", Uri(handler, 0));
        Assert.Equal(
            "/importtool/acme/runs/run-1/diagnostics?streamId=7c9e6679-7425-40de-944b-e07fc1f90ae7&kind=REPEATED_KEY&limit=10",
            Uri(handler, 1));
    }

    [Fact]
    public async Task Run_diagnostics_as_csv_come_back_unread()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "stream,kind\n");
        ImportService imports = new(Http(handler), Options());

        using HttpResponseMessage response = await imports.DownloadRunDiagnosticsCsvAsync("run-1", limit: 5);

        Assert.Equal("/importtool/acme/runs/run-1/diagnostics/csv?limit=5", Uri(handler));
        Assert.Equal("text/csv", handler.LastHeader("Accept"));
        Assert.Equal("stream,kind\n", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Following_an_import_asks_for_an_event_stream()
    {
        // Without the header a server may answer with JSON, and the caller's SSE
        // parser then waits for events that never arrive.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, string.Empty);
        ImportService imports = new(Http(handler), Options());

        using HttpResponseMessage response = await imports.StreamEventsAsync("run-1");

        Assert.Equal("/importtool/acme/runs/run-1/events", Uri(handler));
        Assert.Equal("text/event-stream", handler.LastHeader("Accept"));
    }

    [Fact]
    public async Task A_records_query_carries_the_required_type_and_drops_the_rest()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        ImportService imports = new(Http(handler), Options());

        await imports.ListRecordsAsync("product", outcome: ImportServiceModels.Outcome.FAILED);

        Assert.Equal(
            "/importtool/acme/data/records?type=product&outcome=FAILED&page=0&size=20",
            Uri(handler));
    }

    [Fact]
    public async Task A_stream_file_queue_sends_the_history_limit_only_when_the_caller_chose_it()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """{"pending":[{"id":"9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d","status":"PENDING","loadRank":1}],"pendingTruncated":false,"pendingTotal":1}""");
        ImportService imports = new(Http(handler), Options());

        ImportServiceModels.FileQueue? queue = await imports.ListStreamFilesAsync("str-1");
        await imports.ListStreamFilesAsync("str-1", historyLimit: 5);

        Assert.Equal("/importtool/acme/streams/str-1/files", Uri(handler, 0));
        Assert.Equal("/importtool/acme/streams/str-1/files?historyLimit=5", Uri(handler, 1));
        Assert.Equal(ImportServiceModels.ImportFileStatus.PENDING, queue!.Pending!.Single().Status);
    }

    [Fact]
    public async Task An_uploaded_file_goes_as_the_multipart_part_file_under_its_name_and_is_never_repeated()
    {
        // Emporix dedupes on the content hash: repeating an upload that went
        // through answers 409, so a timed-out upload must not be sent again.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"status":"PENDING"}""");
        ImportService imports = new(Http(handler), Options());
        using MemoryStream csv = new("ID;NAME\n1;A\n"u8.ToArray());

        ImportServiceModels.ImportFile? file = await imports.UploadStreamFileAsync("str-1", csv, "vendors.csv");

        Assert.Equal("/importtool/acme/streams/str-1/files", Uri(handler));
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("name=file; filename=vendors.csv", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("ID;NAME\n1;A\n", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.False(IsRepeatable(handler));
        Assert.Equal(ImportServiceModels.ImportFileStatus.PENDING, file!.Status);
    }

    [Fact]
    public async Task The_upload_limits_are_read_per_stream()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """{"maxUploadBytes":9437184,"gatewayLimited":true,"uploadSupported":true}""");
        ImportService imports = new(Http(handler), Options());

        ImportServiceModels.FileUploadLimits? limits = await imports.GetStreamFileLimitsAsync("str-1");

        Assert.Equal("/importtool/acme/streams/str-1/files/limits", Uri(handler));
        Assert.Equal(9437184, limits!.MaxUploadBytes);
        Assert.True(limits.GatewayLimited);
    }

    [Fact]
    public async Task Reordering_the_file_queue_puts_every_id_in_load_order()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        ImportService imports = new(Http(handler), Options());
        Guid newer = Guid.Parse("c56a4180-65aa-42ec-a945-5fd21dec0538");
        Guid older = Guid.Parse("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d");

        await imports.SetStreamFileOrderAsync("str-1", [older, newer]);

        Assert.Equal("/importtool/acme/streams/str-1/files/order", Uri(handler));
        Assert.Equal(HttpMethod.Put, handler.LastRequest!.Method);
        Assert.Equal(
            """["9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d","c56a4180-65aa-42ec-a945-5fd21dec0538"]""",
            handler.RequestBodies[0]);
    }

    [Fact]
    public async Task Removing_a_queued_file_escapes_both_ids()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        ImportService imports = new(Http(handler), Options());

        await imports.DeleteStreamFileAsync("str/1", "file/1");

        Assert.Equal("/importtool/acme/streams/str%2F1/files/file%2F1", Uri(handler));
        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
    }

    [Fact]
    public async Task Queuing_a_failed_file_again_sends_no_body_and_is_never_repeated()
    {
        // A requeue that went through leaves the file PENDING, and a second
        // one answers 409 because only a FAILED file can be queued again.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"status":"PENDING","loadRank":3}""");
        ImportService imports = new(Http(handler), Options());

        ImportServiceModels.ImportFile? file = await imports.RequeueStreamFileAsync("str/1", "file/1");

        Assert.Equal("/importtool/acme/streams/str%2F1/files/file%2F1/requeue", Uri(handler));
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Null(handler.LastRequest.Content);
        Assert.False(IsRepeatable(handler));
        Assert.Equal(ImportServiceModels.ImportFileStatus.PENDING, file!.Status);
        Assert.Equal(3, file.LoadRank);
    }

    // ---------- Indexing ----------

    [Fact]
    public async Task The_public_index_configuration_is_readable_without_a_service_token()
    {
        // The full configuration carries the write key. A storefront must get
        // the public one, or a browser ends up holding a key that can rewrite
        // the index.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        IndexingService indexing = new(Http(handler), Options());

        await indexing.ListPublicConfigurationsAsync();

        Assert.Equal("/indexing/acme/public/configurations", Uri(handler));
        Assert.Equal(AuthKind.Anonymous, Auth(handler).Kind);
    }

    [Fact]
    public async Task Reading_the_full_index_configuration_uses_a_service_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        IndexingService indexing = new(Http(handler), Options());

        await indexing.ListConfigurationsAsync();

        Assert.Equal("/indexing/acme/configurations", Uri(handler));
        Assert.Equal(AuthKind.Service, Auth(handler).Kind);
    }

    [Fact]
    public async Task Starting_a_reindex_job_is_not_repeatable_but_reading_one_is()
    {
        StubHttpMessageHandler start = new(HttpStatusCode.Created, "{}");
        StubHttpMessageHandler read = new(HttpStatusCode.OK, "{}");

        await new IndexingService(Http(start), Options())
            .StartReindexJobAsync(new IndexingServiceModels.ReindexRequest { EntityType = "product" });
        await new IndexingService(Http(read), Options()).GetReindexJobAsync("job-1");

        Assert.False(IsRepeatable(start));
        Assert.True(IsRepeatable(read));
    }

    // ---------- Pick and pack ----------

    [Fact]
    public async Task Creating_a_list_for_oneself_and_for_a_customer_are_different_methods()
    {
        // Both are the same POST. Which one happens depends on the scope, and
        // without the scope the customerId in the body is ignored — so the two
        // read differently at the call site.
        StubHttpMessageHandler own = new(HttpStatusCode.Created, """{"id":"C1"}""");
        StubHttpMessageHandler employee = new(HttpStatusCode.Created, """{"id":"C2"}""");

        string? a = await new ShoppingListService(Http(own), Options())
            .CreateAsync(new ShoppingListModels.OwnShoppingListCreateRequest { Name = "default" });
        string? b = await new ShoppingListService(Http(employee), Options())
            .CreateForCustomerAsync(new ShoppingListModels.EmployeeShoppingListCreateRequest
            {
                Name = "default",
                CustomerId = "C2",
            });

        Assert.Equal("C1", a);
        Assert.Equal("C2", b);
        Assert.DoesNotContain("customerId", own.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"customerId\":\"C2\"", employee.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_without_a_name_deletes_every_list()
    {
        // Worth pinning: the parameter is optional and omitting it is not «the
        // default list» but «all of them».
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        ShoppingListService lists = new(Http(handler), Options());

        await lists.DeleteAsync("C1");

        Assert.Equal("/shoppinglist/acme/shopping-lists/C1", Uri(handler));
    }

    // ---------- Reward points ----------

    [Fact]
    public async Task Most_of_the_reward_service_leaves_the_tenant_out_of_the_address()
    {
        // Emporix takes the tenant from the access token here. Adding it to the
        // path is a 404.
        StubHttpMessageHandler points = new(HttpStatusCode.OK, "2000");
        StubHttpMessageHandler options = new(HttpStatusCode.OK, "[]");

        int balance = await new RewardPointsService(Http(points), Options()).GetPointsAsync("C1");
        await new RewardPointsService(Http(options), Options()).ListRedeemOptionsAsync();

        Assert.Equal("/reward-points/customer/C1", Uri(points));
        Assert.Equal(2000, balance);

        // The redemption options are the exception: they do name the tenant.
        Assert.Equal("/reward-points/acme/redeemOptions", Uri(options));
    }

    [Fact]
    public async Task Awarding_and_redeeming_points_are_never_repeatable()
    {
        // Points are money. A retry after a timeout awards or spends twice, and
        // nothing in the request lets Emporix recognise the repeat.
        StubHttpMessageHandler add = new(HttpStatusCode.Created, string.Empty);
        StubHttpMessageHandler redeem = new(HttpStatusCode.Created, string.Empty);

        await new RewardPointsService(Http(add), Options())
            .AddPointsAsync("C1", new RewardPointsModels.AddedPoints());
        await new RewardPointsService(Http(redeem), Options())
            .RedeemPointsAsync("C1", new RewardPointsModels.RedeemedPoints());

        Assert.False(IsRepeatable(add));
        Assert.False(IsRepeatable(redeem));
    }

    [Fact]
    public async Task A_shopper_reading_their_own_points_must_bring_a_customer_token()
    {
        // These endpoints carry no customer id at all. A service token would
        // reach them and fail in a way that reads like a permissions problem.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "10");
        RewardPointsService rewards = new(Http(handler), Options());

        await Assert.ThrowsAsync<EmporixConfigurationException>(
            () => rewards.GetMyPointsAsync(AuthContext.Service()));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task A_shopper_with_a_customer_token_reaches_the_public_endpoint()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "1153");
        RewardPointsService rewards = new(Http(handler), Options());

        int balance = await rewards.GetMyPointsAsync(AuthContext.Customer("customer-jwt"));

        Assert.Equal("/reward-points/public/customer", Uri(handler));
        Assert.Equal(AuthKind.Customer, Auth(handler).Kind);
        Assert.Equal(1153, balance);
    }

    // ---------- AI ----------

    [Fact]
    public async Task A_chat_continues_a_conversation_through_the_session_header()
    {
        // The session id is not part of the body. Dropping it starts a new
        // conversation on every turn, which looks like an agent with no memory.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        AiService ai = new(Http(handler), Options());

        await ai.ChatAsync(
            new AiServiceModels.AgenticRequest { AgentId = "a1", Message = "hello" },
            sessionId: "s-42");

        Assert.Equal("/ai-service/acme/agentic/chat", Uri(handler));
        Assert.Equal("s-42", handler.LastHeader("session-id"));
        Assert.False(IsRepeatable(handler));
    }

    [Fact]
    public async Task A_first_chat_sends_no_session_header_at_all()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        AiService ai = new(Http(handler), Options());

        await ai.ChatAsync(new AiServiceModels.AgenticRequest { AgentId = "a1", Message = "hi" });

        Assert.Null(handler.LastHeader("session-id"));
    }

    [Fact]
    public async Task Generation_is_billed_and_therefore_never_repeatable()
    {
        StubHttpMessageHandler texts = new(HttpStatusCode.OK, "{}");
        StubHttpMessageHandler completions = new(HttpStatusCode.OK, "{}");

        await new AiService(Http(texts), Options())
            .GenerateTextAsync(new AiServiceModels.TextGenerationRequest());
        await new AiService(Http(completions), Options())
            .CompleteAsync(new AiServiceModels.CompletionRequest());

        Assert.False(IsRepeatable(texts));
        Assert.False(IsRepeatable(completions));
    }

    [Fact]
    public async Task Searching_is_a_POST_that_reads_and_is_therefore_repeatable()
    {
        // The filter goes in the body because an address has a length limit. It
        // still changes nothing, so a retry after a 503 is safe.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        AiService ai = new(Http(handler), Options());

        await ai.Agents.SearchAsync("name:support", new AiListOptions { PageSize = 5 });

        Assert.Equal(HttpMethod.Post, handler.RequestMethods[0]);
        Assert.Equal("/ai-service/acme/agentic/agents/search?pageSize=5", Uri(handler));
        Assert.Equal("""{"q":"name:support"}""", handler.RequestBodies[0]);
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task The_language_of_an_agent_reaches_the_wire()
    {
        // It used to sit among the headers of the request, where .NET drops it.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"a1"}""");
        AiService ai = new(Http(handler), Options());

        await ai.Agents.ReplaceAsync("a1", new AiServiceModels.AgentRequest(), contentLanguage: "de");

        Assert.Equal(["de"], handler.LastRequest!.Content!.Headers.ContentLanguage);
    }

    [Fact]
    public async Task A_patch_body_is_a_list_of_operations_in_the_APIs_own_spelling()
    {
        // The operation names are uppercase on the wire. A camelCase «replace»
        // is a 400 that reads like a schema problem.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        AiService ai = new(Http(handler), Options());

        await ai.Agents.PatchAsync(
            "a1",
            [
                new AiPatchOperation
                {
                    Op = AiPatchOperationKind.REPLACE,
                    Path = "/enabled",
                    Value = JsonDocument.Parse("true").RootElement.Clone(),
                },
                new AiPatchOperation { Op = AiPatchOperationKind.REMOVE, Path = "/icon" },
            ]);

        Assert.Equal(HttpMethod.Patch, handler.RequestMethods[0]);
        Assert.Equal(
            """[{"op":"REPLACE","path":"/enabled","value":true},{"op":"REMOVE","path":"/icon"}]""",
            handler.RequestBodies[0]);
    }

    [Fact]
    public async Task A_put_that_created_something_reports_its_id_and_one_that_replaced_does_not()
    {
        // Emporix answers 201 with the id when the resource is new and 204 when
        // it already existed. Both are success; only one has an id.
        StubHttpMessageHandler created = new(HttpStatusCode.Created, """{"id":"tok-1"}""");
        StubHttpMessageHandler replaced = new(HttpStatusCode.NoContent, string.Empty);

        string? a = await new AiService(Http(created), Options()).Tokens
            .ReplaceAsync("tok-1", new AiServiceModels.TokenRequest { Name = "slack" });
        string? b = await new AiService(Http(replaced), Options()).Tokens
            .ReplaceAsync("tok-1", new AiServiceModels.TokenRequest { Name = "slack" });

        Assert.Equal("tok-1", a);
        Assert.Null(b);
    }

    [Fact]
    public async Task Reading_a_tool_hands_back_JSON_because_five_shapes_share_the_endpoint()
    {
        // The specification declares a oneOf with no discriminator the generator
        // can use. Deserialising into one of the five would drop the other
        // four's configuration without saying so.
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK, """{"id":"t1","type":"teams","config":{"channelId":"c1"}}""");
        AiService ai = new(Http(handler), Options());

        JsonElement tool = await ai.Tools.GetAsync("t1");

        Assert.Equal("teams", tool.GetProperty("type").GetString());
        Assert.Equal("c1", tool.GetProperty("config").GetProperty("channelId").GetString());
    }

    [Fact]
    public async Task Each_tool_write_names_its_kind_whatever_the_caller_set()
    {
        // «type» is required, and the generated request types hide the base's
        // typed property behind an «object» one that stays null. Without this
        // the body went out with no kind at all.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        AiToolOperations tools = new AiService(Http(handler), Options()).Tools;

        await tools.ReplaceSlackAsync("t", new AiServiceModels.SlackNativeToolRequest { Name = "s" });
        await tools.ReplaceTeamsAsync("t", new AiServiceModels.TeamsNativeToolRequest { Name = "t", Type = "slack" });
        await tools.ReplaceRagCustomAsync("t", new AiServiceModels.RagCustomNativeToolRequest { Name = "c" });
        await tools.ReplaceRagEmporixAsync("t", new AiServiceModels.RagEmporixNativeToolRequest { Name = "e" });

        Assert.Contains("\"type\":\"slack\"", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"type\":\"teams\"", handler.RequestBodies[1], StringComparison.Ordinal);
        Assert.Contains("\"type\":\"rag_custom\"", handler.RequestBodies[2], StringComparison.Ordinal);
        Assert.Contains("\"type\":\"rag_emporix\"", handler.RequestBodies[3], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_search_tool_is_written_whole_under_its_own_kind()
    {
        // The fifth kind, added by the specification of 2026-10-29. Its entity
        // type is hyphenated on the wire: «legal-entity», not «LegalEntity».
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"customer-search"}""");
        AiService ai = new(Http(handler), Options());

        string? id = await ai.Tools.ReplaceSearchAsync(
            "customer-search",
            new AiServiceModels.SearchNativeToolRequest
            {
                Name = "Customer search",
                Enabled = true,
                Config = new AiServiceModels.SearchNativeToolConfig
                {
                    EntityType = AiServiceModels.SearchEntityType.LegalEntity,
                    MaxResults = 3,
                },
            },
            force: true);

        Assert.Equal(HttpMethod.Put, handler.RequestMethods[0]);
        Assert.Equal("/ai-service/acme/agentic/tools/customer-search?force=true", Uri(handler));
        Assert.Contains("\"type\":\"search\"", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"entityType\":\"legal-entity\"", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"maxResults\":3", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Equal("customer-search", id);
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task The_list_options_send_nothing_the_caller_did_not_set()
    {
        StubHttpMessageHandler bare = new(HttpStatusCode.OK, "[]");
        StubHttpMessageHandler full = new(HttpStatusCode.OK, "[]");

        await new AiService(Http(bare), Options()).Agents.ListAsync();
        await new AiService(Http(full), Options()).Agents.ListAsync(new AiListOptions
        {
            Query = "enabled:true",
            PageNumber = 2,
            PageSize = 10,
            Expand = "nativeTools",
            TotalCount = true,
            AcceptLanguage = "de",
        });

        Assert.Equal("/ai-service/acme/agentic/agents", Uri(bare));
        Assert.Null(bare.LastHeader("Accept-Language"));
        Assert.Equal(
            "/ai-service/acme/agentic/agents?q=enabled%3Atrue&pageNumber=2&pageSize=10&expand=nativeTools",
            Uri(full));
        Assert.Equal("de", full.LastHeader("Accept-Language"));
        Assert.Equal("true", full.LastHeader("X-Total-Count"));
    }

    [Fact]
    public async Task An_attachment_goes_up_as_multipart_under_the_name_the_API_expects()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"att-1"}""");
        AiService ai = new(Http(handler), Options());

        await ai.UploadAttachmentAsync("a1", new byte[] { 1, 2, 3 }, "notes.txt", "text/plain");

        Assert.Equal("/ai-service/acme/agentic/a1/attachments", Uri(handler));
        Assert.Contains("name=attachment", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("notes.txt", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.False(IsRepeatable(handler));
    }

    [Fact]
    public async Task An_attachment_without_a_content_type_takes_the_one_its_extension_names()
    {
        // Since 2026-11-20 Emporix refuses a part whose content type does not
        // match its extension, which the octet-stream fallback never did.
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"att-1"}""");
        AiService ai = new(Http(handler), Options());

        await ai.UploadAttachmentAsync("a1", new byte[] { 1 }, "prices.xlsx");
        await ai.UploadAttachmentAsync("a1", new byte[] { 1 }, "Report.PDF");

        Assert.Contains(
            "Content-Type: application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            handler.RequestBodies[0],
            StringComparison.Ordinal);
        Assert.Contains("Content-Type: application/pdf", handler.RequestBodies[1], StringComparison.Ordinal);
        Assert.Equal("application/octet-stream", AiService.AttachmentContentType("legacy.xls"));
    }

    [Fact]
    public async Task Reusing_an_attachment_sends_the_id_instead_of_a_file()
    {
        // The same endpoint as the upload, and the specification declares its
        // body as a oneOf: a file or an id, never both. So the reuse form must
        // carry no file part at all — sending both answers 400.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"att-1","sessionId":"sess-1"}""");
        AiService ai = new(Http(handler), Options());

        AiServiceModels.AttachmentResponse? attachment =
            await ai.ReuseAttachmentAsync("a1", "att-1", "sess-1");

        Assert.Equal("/ai-service/acme/agentic/a1/attachments", Uri(handler));
        Assert.Contains("name=attachmentId", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.DoesNotContain("name=attachment;", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("att-1", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Equal("sess-1", handler.LastHeader("session-id"));
        Assert.Equal("att-1", attachment!.Id);
        Assert.False(IsRepeatable(handler));
    }

    [Fact]
    public async Task Reusing_an_attachment_without_a_session_lets_Emporix_start_one()
    {
        // Optional since the specification of 2026-09-25, as on the upload, and
        // the answer names the session Emporix started — the one to chat in.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"att-1","sessionId":"sess-new"}""");
        AiService ai = new(Http(handler), Options());

        AiServiceModels.AttachmentResponse? attachment = await ai.ReuseAttachmentAsync("a1", "att-1");

        Assert.Null(handler.LastHeader("session-id"));
        Assert.Equal("sess-new", attachment!.SessionId);
    }

    // ---------- RAG indexer ----------

    [Fact]
    public async Task The_rag_indexer_addresses_an_entity_type_rather_than_an_id()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """["name","code"]""");
        RagIndexerService indexer = new(Http(handler), Options());

        IReadOnlyList<string> fields = await indexer.GetRagMetadataAsync("PRODUCT");

        Assert.Equal("/ai-rag-indexer/acme/PRODUCT/rag-metadata", Uri(handler));
        Assert.True(IsRepeatable(handler));
        Assert.Equal(["name", "code"], fields);
    }

    // ---------- Cloud functions ----------

    [Fact]
    public async Task A_cloud_function_is_anonymous_by_default_and_posted_to()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"ok":true}""");
        CloudFunctionService functions = new(Http(handler), Options());

        await functions.InvokeJsonAsync("price-check");

        Assert.Equal("/cloud-functions/acme/functions/price-check", Uri(handler));
        Assert.Equal(HttpMethod.Post, handler.RequestMethods[0]);
        Assert.Equal(AuthKind.Anonymous, Auth(handler).Kind);
    }

    [Fact]
    public async Task A_cloud_function_is_never_repeatable()
    {
        // It is someone else's code. The SDK cannot know whether running it
        // twice is safe, and this is the one call where guessing would be a
        // guess about another system's side effects.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        CloudFunctionService functions = new(Http(handler), Options());

        await functions.InvokeJsonAsync("charge", method: HttpMethod.Get);

        Assert.False(IsRepeatable(handler));
    }

    [Fact]
    public async Task A_cloud_function_sub_path_is_escaped_segment_by_segment()
    {
        // Escaping the whole sub-path at once would turn its slashes into %2F
        // and address a function that does not exist.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        CloudFunctionService functions = new(Http(handler), Options());

        await functions.InvokeJsonAsync("catalogue", path: "/items/a b");

        Assert.Equal("/cloud-functions/acme/functions/catalogue/items/a%20b", Uri(handler));
    }

    [Fact]
    public async Task A_typed_cloud_function_call_uses_the_callers_own_type_information()
    {
        // ADR-0009: the SDK cannot serialise an arbitrary type without
        // reflection, so the caller brings the JsonTypeInfo. TestProduct plays
        // the caller's own type here, serialised by the tests' own context —
        // which is exactly the arrangement a consumer would have.
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK, """{"id":"x","name":"Widget"}""");
        CloudFunctionService functions = new(Http(handler), Options());

        TestProduct? result = await functions.InvokeAsync(
            "echo",
            new TestProduct { Id = "x", Name = "Widget" },
            TestJsonContext.Default.TestProduct,
            TestJsonContext.Default.TestProduct);

        Assert.Equal("Widget", result?.Name);
        Assert.Equal("""{"id":"x","name":"Widget"}""", handler.RequestBodies[0]);
    }

    // ---------- Audit log ----------

    [Fact]
    public async Task The_audit_log_lives_under_changelog_and_pages_from_one()
    {
        // Emporix names the service «changelog» in the address even though it is
        // documented as the audit log, and it pages from one with page/size.
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """{"items":[],"page":1,"size":20,"totalElements":0,"totalPages":0}""");
        AuditLogService audit = new(Http(handler), Options());

        await audit.ListAsync("entity:order entityId:o1");

        Assert.Equal(
            "/changelog/acme/changelogs?page=1&size=20&q=entity%3Aorder%20entityId%3Ao1",
            Uri(handler));
        Assert.True(IsRepeatable(handler));
    }

    [Fact]
    public async Task The_audit_log_page_size_is_capped_at_a_hundred()
    {
        // The API's own maximum. Asking for more is a 400, and finding that out
        // from a live call is slower than finding it out here.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        AuditLogService audit = new(Http(handler), Options());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => audit.ListAsync(size: 101));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task A_schedule_can_be_removed_without_removing_its_configuration()
    {
        // The endpoint arrived in an upstream sync and nothing announced it —
        // the coverage check in SpecPathTests exists so the next one does not
        // have to be found by reading a diff.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        ImportService imports = new(Http(handler), Options());

        await imports.DeleteScheduleAsync("cfg-1");

        Assert.Equal(HttpMethod.Delete, handler.RequestMethods[0]);
        Assert.Equal("/importtool/acme/configs/cfg-1/schedule", Uri(handler));

        // Deleting a schedule that is not there answers 204 as well, so a retry
        // after a dropped connection cannot do harm.
        Assert.True(IsRepeatable(handler));
    }
}
