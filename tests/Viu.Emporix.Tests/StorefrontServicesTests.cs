using System.Net;
using Microsoft.Extensions.Options;

namespace Viu.Emporix.Tests;

public class StorefrontServicesTests
{
    private static readonly AuthContext Shopper = AuthContext.Anonymous();
    private static readonly AuthContext Customer = AuthContext.Customer("token");

    private static IOptions<EmporixOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new EmporixOptions { Tenant = "acme" });

    private static EmporixHttpClient Http(StubHttpMessageHandler handler)
        => new(new HttpClient(handler), Options());

    private static string Uri(StubHttpMessageHandler handler, int index = 0)
        => handler.RequestUris[index].PathAndQuery;

    // ---------- Prices ----------

    [Fact]
    public async Task Price_matching_posts_the_items_and_is_repeatable()
    {
        // The item list does not fit in an address, but the call only reads.
        // The endpoint answers matchResponse, carrying the priceId a cart
        // item cannot be added without.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"priceId":"pr1"}]""");
        PriceService prices = new(Http(handler), Options());

        IReadOnlyList<PriceModels.MatchResponse> matches = await prices.MatchByContextAsync(
            new PriceModels.MatchByContext(),
            Shopper);

        Assert.Equal("pr1", Assert.Single(matches).PriceId);
        Assert.Equal("/price/acme/match-prices-by-context", Uri(handler));
        Assert.True(handler.LastRequest!.Options.TryGetValue(
            EmporixRequestOptions.Idempotent,
            out bool idempotent));
        Assert.True(idempotent);
    }

    [Fact]
    public async Task Price_matching_refuses_a_service_token()
    {
        // With a service token Emporix answers an empty list and no error, which
        // reads like «no prices configured» — the worst kind of failure.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        PriceService prices = new(Http(handler), Options());

        EmporixConfigurationException exception =
            await Assert.ThrowsAsync<EmporixConfigurationException>(async () =>
                await prices.MatchByContextAsync(new PriceModels.MatchByContext(), AuthContext.Service()));

        Assert.Contains("empty list", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Price_matching_splits_long_lists()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"productId":"p1"}]""");
        PriceService prices = new(Http(handler), Options());

        PriceModels.Items[] items = [.. Enumerable.Range(1, 120).Select(_ => new PriceModels.Items())];

        await prices.MatchByContextChunkedAsync(items, new PriceMatchOptions { ChunkSize = 50 }, Shopper);

        Assert.Equal(3, handler.CallCount);
    }

    [Fact]
    public async Task Matching_nothing_makes_no_request()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        PriceService prices = new(Http(handler), Options());

        Assert.Empty(await prices.MatchByContextChunkedAsync([], auth: Shopper));
        Assert.Equal(0, handler.CallCount);
    }

    // ---------- Availability ----------

    [Fact]
    public async Task Availability_is_addressed_by_product_and_site()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"productId":"p1","available":true}""");
        AvailabilityService availability = new(Http(handler), Options());

        AvailabilityModels.Availability? result = await availability.GetAsync("p1", "main");

        Assert.True(result?.Available);
        Assert.Equal("/availability/acme/availability/p1/main", Uri(handler));
    }

    [Fact]
    public async Task A_missing_stock_record_raises_by_default()
    {
        // Assuming availability is the more expensive mistake, so it is opt-in.
        StubHttpMessageHandler handler = new(HttpStatusCode.NotFound, """{"message":"none"}""");
        AvailabilityService availability = new(Http(handler), Options());

        await Assert.ThrowsAsync<EmporixNotFoundException>(async () =>
            await availability.GetAsync("p1", "main"));
    }

    [Fact]
    public async Task A_missing_stock_record_can_count_as_available()
    {
        // For a catalog where most products are always in stock, a missing
        // record means «available», not «unknown».
        StubHttpMessageHandler handler = new(HttpStatusCode.NotFound, """{"message":"none"}""");
        AvailabilityService availability = new(Http(handler), Options());

        AvailabilityModels.Availability? result =
            await availability.GetAsync("p1", "main", treatMissingAsAvailable: true);

        Assert.True(result?.Available);
        Assert.Equal("p1", result?.ProductId);
        Assert.Equal("main", result?.Site);
    }

    [Fact]
    public async Task Other_failures_are_never_treated_as_available()
    {
        // Only 404 is interpreted. A 500 must not turn into «in stock».
        StubHttpMessageHandler handler = new(HttpStatusCode.InternalServerError, """{"message":"boom"}""");
        AvailabilityService availability = new(Http(handler), Options());

        await Assert.ThrowsAsync<EmporixServerException>(async () =>
            await availability.GetAsync("p1", "main", treatMissingAsAvailable: true));
    }

    // ---------- Checkout ----------

    [Fact]
    public async Task Placing_an_order_is_never_marked_repeatable()
    {
        // The whole point of the idempotency gate. A repeated checkout is a
        // duplicate order.
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"orderId":"o1"}""");
        CheckoutService checkout = new(Http(handler), Options());

        await checkout.PlaceOrderAsync(new CheckoutModels.RequestCheckout(), Shopper);

        Assert.False(handler.LastRequest!.Options.TryGetValue(
            EmporixRequestOptions.Idempotent,
            out _));
        Assert.Equal("/checkout/acme/checkouts/order", Uri(handler));
    }

    [Fact]
    public async Task Checkout_forwards_the_saas_token_header()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, "{}");
        CheckoutService checkout = new(Http(handler), Options());

        await checkout.PlaceOrderAsync(new CheckoutModels.RequestCheckout(), Shopper, "saas-1");

        Assert.Equal("saas-1", handler.LastHeader("saas-token"));
    }

    [Fact]
    public async Task Checkout_omits_the_saas_header_when_absent()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, "{}");
        CheckoutService checkout = new(Http(handler), Options());

        await checkout.PlaceOrderAsync(new CheckoutModels.RequestCheckout(), Shopper);

        Assert.Null(handler.LastHeader("saas-token"));
    }

    [Fact]
    public async Task Checkout_refuses_a_service_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, "{}");
        CheckoutService checkout = new(Http(handler), Options());

        await Assert.ThrowsAsync<EmporixConfigurationException>(async () =>
            await checkout.PlaceOrderAsync(new CheckoutModels.RequestCheckout(), AuthContext.Service()));

        Assert.Equal(0, handler.CallCount);
    }

    // ---------- Orders ----------

    [Fact]
    public async Task Own_orders_follow_from_the_token()
    {
        // There is no customer parameter, and there must not be one.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"o1"}]""");
        OrderService orders = new(Http(handler), Options());

        PaginatedItems<OrderV2Models.Order> page =
            await orders.ListMineAsync(Customer);

        Assert.Single(page.Items);
        Assert.DoesNotContain("customer", Uri(handler), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Own_orders_refuse_a_service_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        OrderService orders = new(Http(handler), Options());

        await Assert.ThrowsAsync<EmporixConfigurationException>(async () =>
            await orders.ListMineAsync(AuthContext.Service()));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task A_status_change_posts_a_transition()
    {
        // Emporix has no «set status» endpoint. A status change is a transition
        // the server may or may not allow from where the order stands.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        OrderService orders = new(Http(handler), Options());

        await orders.ChangeStatusAsync("o1", OrderV2Models.OrderStatus.SHIPPED, Customer);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("/order-v2/acme/orders/o1/transitions", Uri(handler));
        Assert.Contains("SHIPPED", handler.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelling_is_the_declined_transition()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        OrderService orders = new(Http(handler), Options());

        await orders.CancelAsync("o1", Customer);

        Assert.Contains("DECLINED", handler.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Storefront_and_administrative_orders_are_separate_collections()
    {
        // /orders is what a shopper sees; /salesorders is the back office. Using
        // one for the other is a 404 at best and a data leak at worst.
        StubHttpMessageHandler shopper = new(HttpStatusCode.OK, """[{"id":"o1"}]""");
        StubHttpMessageHandler admin = new(HttpStatusCode.OK, """[{"id":"o1"}]""");

        await new OrderService(Http(shopper), Options()).ListMineAsync(Customer);
        await new SalesOrderService(Http(admin), Options()).ListAsync();

        Assert.StartsWith("/order-v2/acme/orders", Uri(shopper), StringComparison.Ordinal);
        Assert.StartsWith("/order-v2/acme/salesorders", Uri(admin), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_legal_entity_has_its_own_order_list()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"o1"}]""");
        OrderService orders = new(Http(handler), Options());

        await orders.ListForLegalEntityAsync("le-1", Customer);

        Assert.StartsWith("/order-v2/acme/legal-entity-orders/le-1", Uri(handler), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Creating_a_sales_order_is_never_repeatable()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, "{}");
        SalesOrderService orders = new(Http(handler), Options());

        await orders.CreateAsync(new OrderV2Models.SalesOrderCreationDto());

        Assert.False(handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Idempotent, out _));
    }

    [Fact]
    public async Task Calculating_only_reads_and_is_repeatable()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        SalesOrderService orders = new(Http(handler), Options());

        await orders.CalculateAsync("o1", new OrderV2Models.OrderCalculationDto());

        Assert.True(handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Idempotent, out bool idempotent));
        Assert.True(idempotent);
        Assert.Equal("/order-v2/acme/salesorders/o1/calculations", Uri(handler));
    }

    // ---------- Media ----------

    [Fact]
    public async Task Media_calls_default_to_a_service_token()
    {
        // The media scopes are server-side only; storefronts read images through
        // the product they belong to.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"a1"}""");
        MediaService media = new(Http(handler), Options());

        await media.GetAsync("a1");

        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        Assert.Equal(AuthKind.Service, auth.Kind);
        Assert.Equal("/media/acme/assets/a1", Uri(handler));
    }

    [Fact]
    public async Task Downloading_returns_the_response_unread()
    {
        // An asset can be large; buffering it is the caller's decision.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "binary-ish");
        MediaService media = new(Http(handler), Options());

        using HttpResponseMessage response = await media.DownloadAsync("a1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/media/acme/assets/a1/download", Uri(handler));
    }

    [Fact]
    public async Task Downloading_leaves_error_statuses_to_the_caller()
    {
        // A public asset answers with a redirect rather than bytes, so the raw
        // path deliberately does not translate statuses.
        StubHttpMessageHandler handler = new(HttpStatusCode.Found, string.Empty);
        MediaService media = new(Http(handler), Options());

        using HttpResponseMessage response = await media.DownloadAsync("a1");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
    }

    [Fact]
    public async Task A_download_url_spells_the_disposition_as_the_specification_does()
    {
        // The members are Inline and Attachment. ToString would send those, and
        // the specification allows only the lowercase values.
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """{"provider":"GCS","url":"https://storage.example/a1","expiresAt":"2026-09-28T12:15:00Z"}""");
        MediaService media = new(Http(handler), Options());

        MediaModels.DownloadUrl? plain = await media.GetDownloadUrlAsync("a1");
        await media.GetDownloadUrlAsync("a1", MediaModels.Disposition.Inline);

        Assert.Equal("/media/acme/assets/a1/download-url", Uri(handler, 0));
        Assert.Equal("/media/acme/assets/a1/download-url?disposition=inline", Uri(handler, 1));
        Assert.Equal(MediaModels.DownloadUrlProvider.GCS, plain!.Provider);
        Assert.Equal("https://storage.example/a1", plain.Url);
    }

    [Fact]
    public async Task Starting_an_upload_session_is_not_repeatable()
    {
        // Each call creates another pending asset.
        StubHttpMessageHandler handler = new(
            HttpStatusCode.Created,
            """
            {"id":"a2","provider":"GCS","status":"PENDING","expiresAt":"2026-09-28T13:00:00Z",
             "upload":{"method":"PUT","url":"https://storage.example/a2","headers":{"Content-Type":"application/pdf"}}}
            """);
        MediaService media = new(Http(handler), Options());

        MediaModels.UploadSession? session = await media.StartUploadSessionAsync(
            new MediaModels.UploadSessionRequest { Type = MediaModels.AssetCreateBlobType.BLOB });

        Assert.Equal(HttpMethod.Post, handler.RequestMethods[0]);
        Assert.Equal("/media/acme/assets/upload-session", Uri(handler));
        Assert.Contains("\"type\":\"BLOB\"", handler.RequestBodies[0], StringComparison.Ordinal);
        // The generated default, in the specification's spelling rather than
        // the member's — Put would not be a value Emporix declares.
        Assert.Contains("\"uploadType\":\"put\"", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.False(handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Idempotent, out _));
        Assert.Equal("a2", session!.Id);
        Assert.Equal(MediaModels.UploadMethod.PUT, session.Upload.Method);
        Assert.Equal("application/pdf", session.Upload.Headers!["Content-Type"]);
    }

    [Fact]
    public async Task Patching_an_asset_sends_the_operations_as_an_array()
    {
        // The one endpoint that changes a BLOB asset without re-uploading the
        // file. The body is a JSON Patch document, so it is an array at the top
        // level rather than the object every other write here sends.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        MediaService media = new(Http(handler), Options());

        await media.PatchAsync(
            "a1",
            [
                new MediaPatchOperation
                {
                    Op = MediaModels.PatchOperationOp.Add,
                    Path = "/refIds/-",
                    Value = System.Text.Json.JsonDocument
                        .Parse("""{"type":"PRODUCT","id":"p1"}""").RootElement,
                },
            ]);

        Assert.Equal(HttpMethod.Patch, handler.LastRequest!.Method);
        Assert.Equal("/media/acme/assets/a1", Uri(handler));
        Assert.StartsWith("[", handler.RequestBodies[0].TrimStart(), StringComparison.Ordinal);
        Assert.Contains("\"op\":\"add\"", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("/refIds/-", handler.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Patching_an_asset_is_never_repeated()
    {
        // Appending to /refIds/- adds an entry each time it runs, so a retry
        // after a timeout would leave the reference twice. The gate is per
        // request, so no patch here may be marked repeatable.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        MediaService media = new(Http(handler), Options());

        await media.PatchAsync(
            "a1",
            [
                new MediaPatchOperation
                {
                    Op = MediaModels.PatchOperationOp.Replace,
                    Path = "/url",
                    Value = System.Text.Json.JsonDocument
                        .Parse("\"https://example.test/a\"").RootElement,
                },
            ]);

        Assert.False(handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Idempotent, out _));
    }

    [Fact]
    public async Task Patching_an_asset_with_no_operations_is_rejected()
    {
        // An empty JSON Patch document is a call that cannot change anything.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        MediaService media = new(Http(handler), Options());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await media.PatchAsync("a1", []));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Attaching_echoes_back_everything_the_replacement_needs()
    {
        // The endpoint replaces the asset rather than merging into it, and it
        // rejected this body three times in a row against tenant viu: first for
        // a missing access, then a missing url, then a missing metadata.version.
        // Each is read from the asset first and sent back unchanged.
        StubHttpMessageHandler handler = new((request, _) => StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            request.Method == HttpMethod.Get
                ? """
                  {"id":"a1","type":"LINK","access":"PUBLIC",
                   "url":"https://example.test/a","refIds":[],
                   "metadata":{"version":7}}
                  """
                : """{"id":"a1"}"""));
        MediaService media = new(Http(handler), Options());

        await media.AttachToProductAsync("a1", "p1");

        string body = handler.RequestBodies[^1];

        Assert.Contains("\"access\":\"PUBLIC\"", body, StringComparison.Ordinal);
        Assert.Contains("https://example.test/a", body, StringComparison.Ordinal);
        Assert.Contains("\"version\":7", body, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"p1\"", body, StringComparison.Ordinal);
    }

    // ---------- Shared ----------

    [Fact]
    public async Task Empty_identifiers_are_rejected()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new AvailabilityService(Http(handler), Options()).GetAsync("", "main"));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new OrderService(Http(handler), Options()).GetAsync(" ", Customer));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new MediaService(Http(handler), Options()).GetAsync(""));

        Assert.Equal(0, handler.CallCount);
    }

    // ---------- Price models and price lists ----------

    [Fact]
    public async Task Explicit_matching_spells_the_context_out()
    {
        // Unlike MatchByContext this works from a service token, because the
        // currency and site are in the request rather than in the token.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"priceId":"p1"}]""");
        PriceService prices = new(Http(handler), Options());

        IReadOnlyList<PriceModels.MatchResponse> matches = await prices.MatchAsync(
            new PriceModels.Match { TargetCurrency = "CHF", SiteCode = "main" });

        Assert.Single(matches);
        Assert.Equal("/price/acme/match-prices", Uri(handler));

        // The body is match, not searchPrices: that is what the endpoint requires.
        Assert.Contains("\"targetCurrency\":\"CHF\"", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"targetLocation\":", handler.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Price_search_sends_the_item_ids_and_reads_prices_grouped_by_item()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.OK,
            """[{"itemId":"i1","prices":[]},{"itemId":"i2","prices":[{"id":"p1","currency":"CHF"}]}]""");
        PriceService prices = new(Http(handler), Options());

        IReadOnlyList<PriceModels.ItemPricesResponse> found = await prices.SearchAsync(
            new PriceModels.SearchPrices { ItemIds = ["i1", "i2"], Currency = "CHF" });

        // Not paged: the specification declares no paging parameters.
        Assert.Equal("/price/acme/prices/search", Uri(handler));
        Assert.Contains("\"itemIds\":[\"i1\",\"i2\"]", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Equal(["i1", "i2"], found.Select(item => item.ItemId));
        Assert.Empty(found[0].Prices!);
        Assert.Equal("p1", Assert.Single(found[1].Prices!).Id);
    }

    [Fact]
    public async Task Price_models_live_under_their_own_path()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"m1"}""");
        PriceService prices = new(Http(handler), Options());

        await prices.Models.GetAsync("m1");

        Assert.Equal("/price/acme/priceModels/m1", Uri(handler));
    }

    [Fact]
    public async Task A_price_inside_a_list_is_addressed_through_the_list()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"p1"}""");
        PriceService prices = new(Http(handler), Options());

        await prices.Lists.GetPriceAsync("l1", "p1");

        Assert.Equal("/price/acme/price-lists/l1/prices/p1", Uri(handler));
    }

    [Fact]
    public async Task Bulk_calls_with_nothing_to_do_make_no_request()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        PriceService prices = new(Http(handler), Options());

        Assert.Empty(await prices.CreateManyAsync([]));
        Assert.Empty(await prices.Lists.AddPricesAsync("l1", []));
        Assert.Empty(await prices.Lists.DeletePricesAsync("l1", []));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Searching_a_price_list_only_reads()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"l1"}]""");
        PriceService prices = new(Http(handler), Options());

        await prices.Lists.SearchAsync("name:summer");

        Assert.Equal(HttpMethod.Post, handler.RequestMethods[0]);
        Assert.True(handler.LastRequest!.Options.TryGetValue(
            EmporixRequestOptions.Idempotent,
            out bool idempotent));
        Assert.True(idempotent);
    }
}
