using System.Globalization;
using Microsoft.Extensions.Options;
using Viu.Emporix.QuoteModels;

namespace Viu.Emporix;

/// <summary>
/// Quotes — a negotiated price, before it becomes an order.
/// </summary>
/// <remarks>
/// <para>
/// This is what <see cref="CheckoutService.PlaceOrderFromQuoteAsync"/> has been
/// pointing at. A buyer asks, a seller prices, and the accepted quote becomes an
/// order without re-pricing anything.
/// </para>
/// <para>
/// A quote moves through statuses rather than being edited freely: use
/// <see cref="ChangeStatusAsync"/> to advance it and <see cref="UpdateAsync"/>
/// to change what is in it.
/// </para>
/// </remarks>
public sealed class QuoteService
{
    private readonly EmporixHttpClient _http;
    private readonly string _tenant;

    internal QuoteService(EmporixHttpClient http, IOptions<EmporixOptions> options)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);

        _http = http;
        _tenant = options.Value.Tenant;
    }

    private string BasePath => $"/quote/{_tenant}/quotes";

    /// <summary>The reasons a quote may be rejected or requested.</summary>
    public QuoteReasonOperations Reasons => new(_http, _tenant);

    /// <summary>Fetches a quote.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<QuoteResponse?> GetAsync(
        string quoteId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}",
                Auth = Defaults.Service(auth),
            },
            QuoteJsonContext.Default.QuoteResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Fetches one page of quotes.</summary>
    /// <param name="query">An optional Emporix filter.</param>
    /// <param name="pageNumber">The page number, counting from 1.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// With a customer's own token this lists that customer's quotes; with a
    /// service token, the tenant's. Emporix decides from the token.
    /// </remarks>
    public async Task<PaginatedItems<QuoteResponse>> ListAsync(
        string? query = null,
        int pageNumber = 1,
        int pageSize = 60,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        List<KeyValuePair<string, string?>> parameters =
        [
            new("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)),
            new("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)),
            new("q", query),
        ];

        return await _http.SendPageAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Query = parameters,
            },
            QuoteJsonContext.Default.ListQuoteResponse,
            pageNumber,
            pageSize,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Requests a quote.</summary>
    /// <param name="quote">
    /// What is being asked for: a <see cref="QuoteCreateRequest"/> to build one
    /// by hand, or a <see cref="QuoteCreateFromCartRequest"/> to have Emporix
    /// build it from a cart. The specification declares this body as a
    /// <c>oneOf</c> over the two, and they share almost no fields — the second
    /// names a <c>cartId</c> and carries no items at all.
    /// </param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// Deliberately not repeatable: a retried request is a second quote for the
    /// same enquiry, and a seller then prices the same thing twice.
    /// </remarks>
    public async Task<QuoteIdResponse?> CreateAsync(
        IEmporixQuoteCreation quote,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(quote);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    quote,
                    QuoteJsonContext.Default.IEmporixQuoteCreation),
            },
            QuoteJsonContext.Default.QuoteIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Changes what a quote contains.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="changes">The fields to change.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// <para>
    /// Mostly the seller's side: prices, items, validity. Whether it is allowed
    /// depends on the quote's status — a quote already accepted does not change.
    /// </para>
    /// <para>
    /// <see cref="PatchOperation.Path"/> is a string holding the real pointer,
    /// such as <c>/items/{the item id}/price</c>; the specification used to list
    /// the templates as an enum, which could not carry an item id.
    /// </para>
    /// <para>
    /// A customer answers a quote in <c>IN_PROGRESS</c> by adding a message: an
    /// <c>ADD</c> on <c>/message</c> whose value is <c>{"value": "…"}</c>, at most
    /// 500 characters, the shape of <see cref="QuoteAddMessage"/>. It must be the
    /// only operation in the request and is refused with <c>400</c> in any other
    /// status. A customer changing the status of a quote in <c>IN_PROGRESS</c> gets
    /// <c>400</c> with <see cref="ErrorResponseErrorCode.QUOTE_NOT_OPEN_FOR_CUSTOMER"/>,
    /// and only an employee may <c>REPLACE</c> <c>/comment</c>.
    /// </para>
    /// </remarks>
    public Task UpdateAsync(
        string quoteId,
        QuoteUpdateRequest changes,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);
        ArgumentNullException.ThrowIfNull(changes);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Patch,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    changes,
                    QuoteJsonContext.Default.QuoteUpdateRequest),
            },
            cancellationToken);
    }

    /// <summary>Moves a quote to another status.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="status">The target status.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="EmporixValidationException">
    /// The transition is not allowed from where the quote stands.
    /// </exception>
    /// <remarks>
    /// Accepting is what makes a quote usable by
    /// <see cref="CheckoutService.PlaceOrderFromQuoteAsync"/>.
    /// </remarks>
    public Task ChangeStatusAsync(
        string quoteId,
        QuoteUpdateStatus status,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);
        ArgumentNullException.ThrowIfNull(status);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Patch,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    status,
                    QuoteJsonContext.Default.QuoteUpdateStatus),
            },
            cancellationToken);
    }

    /// <summary>Deletes a quote.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task DeleteAsync(
        string quoteId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }

    /// <summary>Reads a quote's history.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// <para>
    /// Who changed what, and when — the record a negotiation leaves behind.
    /// </para>
    /// <para>
    /// <see cref="QuoteHistoryEntry.NewValue"/> and
    /// <see cref="QuoteHistoryEntry.PreviousValue"/> are raw JSON because their
    /// shape depends on the path: a plain string for <c>/validTo</c>, an object
    /// for <c>/status</c>. A message added on <c>/message</c> comes back as an
    /// <c>ADD</c> on <c>/comment</c> with the text in <c>employeeComment</c> —
    /// the shape of <see cref="QuoteHistoryComment"/> — whoever wrote it;
    /// <see cref="QuoteHistoryEntry.UserType"/> says who.
    /// </para>
    /// </remarks>
    public async Task<IReadOnlyList<QuoteHistoryEntry>> GetHistoryAsync(
        string quoteId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}/history",
                Auth = Defaults.Service(auth),
            },
            // QuoteHistory is the list itself: the generator turns the array
            // schema into a collection class. A list of them read an array of
            // arrays and threw on the first entry of any history.
            QuoteJsonContext.Default.QuoteHistory,
            cancellationToken).ConfigureAwait(false) ?? [];
    }

    /// <summary>Renders a quote as a PDF.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The response, undisposed — the caller owns it.</returns>
    /// <remarks>
    /// The response is a document, not JSON, so it comes back raw and the caller
    /// decides whether to stream or buffer it. Error statuses are not translated
    /// here for the same reason.
    /// </remarks>
    public Task<HttpResponseMessage> RenderPdfAsync(
        string quoteId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);

        return _http.SendRawAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}/pdf",
                Auth = Defaults.Service(auth),

                // Rendering produces a document rather than changing the quote,
                // so a retry costs a second render and nothing else.
                Idempotent = true,
            },
            cancellationToken: cancellationToken);
    }

    /// <summary>Emails a quote to its customer, with the quote PDF attached.</summary>
    /// <param name="quoteId">The quote id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="EmporixValidationException">
    /// The quote is not in the <c>IN_PROGRESS</c> status.
    /// </exception>
    /// <remarks>
    /// <para>
    /// This is how a seller shares a quote that cannot be moved to <c>OPEN</c>
    /// yet, for example one with items that have no price or without
    /// addresses. The quote is sent as it is and nothing on it changes: not its
    /// status, items, prices or addresses. The request has no body.
    /// </para>
    /// <para>
    /// Only the seller side can send. With a customer's token Emporix answers
    /// <c>403</c>, which is why the default is a service token. The email goes
    /// to the customer of the quote, and it is not sent at all when the PDF
    /// cannot be generated. The <c>204</c> says Emporix accepted the request,
    /// not that the email went out.
    /// </para>
    /// <para>
    /// Deliberately not repeatable: a retry after a timeout sends the customer a
    /// second email.
    /// </para>
    /// </remarks>
    public Task SendToCustomerAsync(
        string quoteId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteId)}/send",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }
}

/// <summary>
/// The reasons a quote carries.
/// </summary>
/// <remarks>
/// Configured per tenant: why a quote was requested, or why it was turned down.
/// Reached through <see cref="QuoteService.Reasons"/>.
/// </remarks>
public sealed class QuoteReasonOperations
{
    private readonly EmporixHttpClient _http;
    private readonly string _tenant;

    internal QuoteReasonOperations(EmporixHttpClient http, string tenant)
    {
        _http = http;
        _tenant = tenant;
    }

    private string BasePath => $"/quote/{_tenant}/quote-reasons";

    /// <summary>Lists the reasons.</summary>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<QuoteReasonResponse>> ListAsync(
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
        => await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = BasePath,
                Auth = Defaults.Service(auth),
            },
            QuoteJsonContext.Default.ListQuoteReasonResponse,
            cancellationToken).ConfigureAwait(false) ?? [];

    /// <summary>Fetches one reason.</summary>
    /// <param name="quoteReasonId">The reason id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<QuoteReasonResponse?> GetAsync(
        string quoteReasonId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteReasonId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteReasonId)}",
                Auth = Defaults.Service(auth),
            },
            QuoteJsonContext.Default.QuoteReasonResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Creates a reason.</summary>
    /// <param name="reason">The reason to create.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<QuoteReasonIdResponse?> CreateAsync(
        QuoteReasonCreateRequest reason,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reason);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    reason,
                    QuoteJsonContext.Default.QuoteReasonCreateRequest),
            },
            QuoteJsonContext.Default.QuoteReasonIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Replaces a reason.</summary>
    /// <param name="quoteReasonId">The reason id.</param>
    /// <param name="reason">The new state.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task ReplaceAsync(
        string quoteReasonId,
        QuoteReasonUpdateRequest reason,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteReasonId);
        ArgumentNullException.ThrowIfNull(reason);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Put,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteReasonId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    reason,
                    QuoteJsonContext.Default.QuoteReasonUpdateRequest),
            },
            cancellationToken);
    }

    /// <summary>Deletes a reason.</summary>
    /// <param name="quoteReasonId">The reason id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>Quotes already carrying it keep the reason they were given.</remarks>
    public Task DeleteAsync(
        string quoteReasonId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quoteReasonId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(quoteReasonId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }
}
