using System.Globalization;
using Microsoft.Extensions.Options;
using Viu.Emporix.IamModels;

namespace Viu.Emporix;

/// <summary>
/// Identity and access — users, groups, and what they may do.
/// </summary>
/// <remarks>
/// <para>
/// The widest service in the API, and it divides along what is configurable and
/// what is not. <see cref="Users"/>, <see cref="Groups"/> and
/// <see cref="AccessControls"/> are managed, and so are a tenant's custom
/// scopes; templates are Emporix's own catalogue and read-only here.
/// </para>
/// <para>
/// The older model of roles, permissions and resources is gone: Emporix
/// deprecated it on 2026-05-13 and removed it in November 2026. An access
/// control is now a set of scopes, and what a user may do is
/// <see cref="IamUserOperations.ListScopesAsync"/>.
/// </para>
/// <para>
/// B2B group membership lives here rather than under customers: putting a
/// company's people into a group is <see cref="IamGroupOperations.AddMemberAsync"/>,
/// not anything on <see cref="CustomerAdminService"/>.
/// </para>
/// </remarks>
public sealed class IamService
{
    private readonly EmporixHttpClient _http;
    private readonly string _tenant;

    internal IamService(EmporixHttpClient http, IOptions<EmporixOptions> options)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);

        _http = http;
        _tenant = options.Value.Tenant;
    }

    private string BasePath => $"/iam/{_tenant}";

    /// <summary>Users, and what each of them may do.</summary>
    public IamUserOperations Users => new(_http, _tenant);

    /// <summary>Groups, and who is in them.</summary>
    public IamGroupOperations Groups => new(_http, _tenant);

    /// <summary>Access controls — a named set of scopes a group is granted.</summary>
    public IamAccessControlOperations AccessControls => new(_http, _tenant);

    /// <summary>Lists the scopes.</summary>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<CustomScopeQueryDocument>> ListScopesAsync(
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
        => await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/scopes",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListCustomScopeQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];

    /// <summary>Fetches a scope.</summary>
    /// <param name="scopeId">The scope id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<CustomScopeQueryDocument?> GetScopeAsync(
        string scopeId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/scopes/{Uri.EscapeDataString(scopeId)}",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.CustomScopeQueryDocument,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Replaces a scope.</summary>
    /// <param name="scopeId">The scope id.</param>
    /// <param name="scope">The new state.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<CustomScopeIdResponse?> ReplaceScopeAsync(
        string scopeId,
        CustomScopeUpsertRequest scope,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);
        ArgumentNullException.ThrowIfNull(scope);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Put,
                Path = $"{BasePath}/scopes/{Uri.EscapeDataString(scopeId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    scope,
                    IamJsonContext.Default.CustomScopeUpsertRequest),
            },
            IamJsonContext.Default.CustomScopeIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes a scope.</summary>
    /// <param name="scopeId">The scope id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// Tokens already minted keep the scope until they expire — revoking here
    /// is not immediate.
    /// </remarks>
    public Task DeleteScopeAsync(
        string scopeId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/scopes/{Uri.EscapeDataString(scopeId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }

    /// <summary>Lists the access-control templates.</summary>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>The ready-made grants a tenant can start from.</remarks>
    public async Task<IReadOnlyList<TemplateQueryDocument>> ListTemplatesAsync(
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
        => await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/templates",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListTemplateQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];

    internal static List<KeyValuePair<string, string?>> Paging(int pageNumber, int pageSize) =>
    [
        new("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)),
        new("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)),
    ];
}

/// <summary>
/// Users, and what each of them may do.
/// </summary>
/// <remarks>
/// Reached through <see cref="IamService.Users"/>. The <c>me</c> calls answer
/// for whoever the token belongs to, which is how an application finds out its
/// own scopes without knowing its user id.
/// </remarks>
public sealed class IamUserOperations
{
    private readonly EmporixHttpClient _http;
    private readonly string _tenant;

    internal IamUserOperations(EmporixHttpClient http, string tenant)
    {
        _http = http;
        _tenant = tenant;
    }

    private string BasePath => $"/iam/{_tenant}/users";

    /// <summary>Fetches a user.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<UserExtendedResponse?> GetAsync(
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.UserExtendedResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Fetches the user the token belongs to.</summary>
    /// <param name="auth">What to authorise with. Required.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<UserResponse?> GetMeAsync(
        AuthContext auth,
        CancellationToken cancellationToken = default)
        => await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/me",
                Auth = auth,
            },
            IamJsonContext.Default.UserResponse,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Fetches one page of users.</summary>
    /// <param name="pageNumber">The page number, counting from 1.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<PaginatedItems<UserExtendedResponse>> ListAsync(
        int pageNumber = 1,
        int pageSize = 60,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        return await _http.SendPageAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Query = IamService.Paging(pageNumber, pageSize),
            },
            IamJsonContext.Default.ListUserExtendedResponse,
            pageNumber,
            pageSize,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Lists a vendor's users.</summary>
    /// <param name="vendorId">The vendor.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<UserResponse>> ListForVendorAsync(
        string vendorId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(vendorId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/vendors/{Uri.EscapeDataString(vendorId)}",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListUserResponse,
            cancellationToken).ConfigureAwait(false) ?? [];
    }

    /// <summary>Creates a user.</summary>
    /// <param name="user">The user to create.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<UserIdResponse?> CreateAsync(
        UserCreateRequest user,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(user, IamJsonContext.Default.UserCreateRequest),
            },
            IamJsonContext.Default.UserIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Replaces a user.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="user">The new state.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task ReplaceAsync(
        string userId,
        UserUpdateRequest user,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(user);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Put,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(user, IamJsonContext.Default.UserUpdateRequest),
            },
            cancellationToken);
    }

    /// <summary>Deletes a user.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task DeleteAsync(
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }

    /// <summary>Lists a user's access controls.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<AccessControlQueryDocument>> ListAccessControlsAsync(
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}/access-controls",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListAccessControlQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];
    }

    /// <summary>Lists a user's scopes.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<UserScopesResponse?> ListScopesAsync(
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}/scopes",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.UserScopesResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Lists the access controls of whoever the token belongs to.</summary>
    /// <param name="auth">What to authorise with. Required.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<AccessControlQueryDocument>> ListMyAccessControlsAsync(
        AuthContext auth,
        CancellationToken cancellationToken = default)
        => await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/me/access-controls",
                Auth = auth,
            },
            IamJsonContext.Default.ListAccessControlQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];

    /// <summary>Lists the scopes of whoever the token belongs to.</summary>
    /// <param name="auth">What to authorise with. Required.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// How an application finds out what its own token is good for, without
    /// knowing its user id.
    /// </remarks>
    public async Task<UserScopesResponse?> ListMyScopesAsync(
        AuthContext auth,
        CancellationToken cancellationToken = default)
        => await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/me/scopes",
                Auth = auth,
            },
            IamJsonContext.Default.UserScopesResponse,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Lists the groups a user belongs to.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<GroupsQueryDocument>> ListGroupsAsync(
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}/groups",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListGroupsQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];
    }

    /// <summary>Reads one of a user's group memberships.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="groupId">The group.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<GroupsQueryDocument?> GetGroupAsync(
        string userId,
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}/groups"
                    + $"/{Uri.EscapeDataString(groupId)}",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.GroupsQueryDocument,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Removes a user from every group.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// What to call when someone leaves: it strips whatever their group
    /// memberships granted, without deleting the user.
    /// </remarks>
    public Task RemoveFromAllGroupsAsync(
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(userId)}/groups",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }
}

/// <summary>
/// Groups, and who is in them.
/// </summary>
/// <remarks>
/// Reached through <see cref="IamService.Groups"/>. This is where B2B group
/// membership lives — a company's people are put into a group here, not through
/// the customer services.
/// </remarks>
public sealed class IamGroupOperations
{
    private readonly EmporixHttpClient _http;
    private readonly string _tenant;

    internal IamGroupOperations(EmporixHttpClient http, string tenant)
    {
        _http = http;
        _tenant = tenant;
    }

    private string BasePath => $"/iam/{_tenant}/groups";

    /// <summary>Fetches one page of groups.</summary>
    /// <param name="query">An optional Emporix filter, for example by legal entity.</param>
    /// <param name="pageNumber">The page number, counting from 1.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<PaginatedItems<GroupsQueryDocument>> ListAsync(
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
            .. IamService.Paging(pageNumber, pageSize),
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
            IamJsonContext.Default.ListGroupsQueryDocument,
            pageNumber,
            pageSize,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Fetches a group.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<GroupsQueryDocument?> GetAsync(
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.GroupsQueryDocument,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Creates a group.</summary>
    /// <param name="group">The group to create.</param>
    /// <param name="auth">
    /// What to authorise with; a service token when omitted. It needs
    /// <c>iam.group_manage</c>.
    /// </param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// <para>
    /// <see cref="GroupCreateRequest.CustomInstanceRestrictions"/> limits which
    /// custom instances of a type the members can view and manage. It only
    /// narrows access the group's access controls already grant, and cannot be
    /// combined with <c>b2b.legalEntityId</c>. Each condition inside
    /// <see cref="AnyOf.AllOf"/> is a
    /// <see cref="System.Text.Json.JsonElement"/>, because the specification
    /// declares it as a union of two shapes without a discriminator: either
    /// <c>{"field": "mixins.document.companyCode", "in": ["0101"]}</c> or
    /// <c>{"field": "mixins.document.approverId", "is": "CURRENT_USER"}</c>.
    /// A malformed restriction is answered with <c>400</c>.
    /// </para>
    /// <para>
    /// Until the specification synced on 2026-12-31 it named
    /// <c>iam.group_read</c> for this call. The restrictions are taken from
    /// the specification; not verified against a live tenant.
    /// </para>
    /// </remarks>
    public async Task<GroupIdResponse?> CreateAsync(
        GroupCreateRequest group,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    group,
                    IamJsonContext.Default.GroupCreateRequest),
            },
            IamJsonContext.Default.GroupIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Replaces a group.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="group">The new state.</param>
    /// <param name="auth">
    /// What to authorise with; a service token when omitted. It needs
    /// <c>iam.group_manage</c>.
    /// </param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// <para>
    /// <see cref="GroupUpdateRequest.CustomInstanceRestrictions"/> is the one
    /// field this replace does not overwrite blindly: left <see langword="null"/>
    /// the stored restrictions stay, an empty list removes them all, and a
    /// non-empty list replaces them. The system groups <c>CUSTOMER</c>,
    /// <c>BO_USER</c>, <c>BO_MANAGER</c>, <c>BO_ADMIN</c> and
    /// <c>SUPPORT_USER</c> take none, and neither does a group with
    /// <c>b2b.legalEntityId</c>; to add one, send an empty list in the same
    /// request. See <see cref="CreateAsync"/> for the shape of a condition.
    /// </para>
    /// <para>
    /// Emporix answers <c>409</c> when <c>metadata.version</c> is not the
    /// latest, or when another request changed the group at the same time —
    /// which can happen without a version whenever the request sets
    /// restrictions or <c>b2b.legalEntityId</c>. The SDK does not repeat it:
    /// fetch the group with <see cref="GetAsync"/> and send the request again.
    /// Taken from the specification as synced on 2026-12-31; not verified
    /// against a live tenant.
    /// </para>
    /// </remarks>
    public Task ReplaceAsync(
        string groupId,
        GroupUpdateRequest group,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);
        ArgumentNullException.ThrowIfNull(group);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Put,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    group,
                    IamJsonContext.Default.GroupUpdateRequest),
            },
            cancellationToken);
    }

    /// <summary>Deletes a group that has no members.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// A group that still has members answers <c>400</c> and stays: empty it
    /// with <see cref="RemoveAllMembersAsync"/> first, or use
    /// <see cref="DeleteWithMembersAsync"/>. The system groups <c>CUSTOMER</c>,
    /// <c>BO_USER</c>, <c>BO_MANAGER</c>, <c>BO_ADMIN</c> and
    /// <c>SUPPORT_USER</c> answer <c>400</c> whatever the case of their code,
    /// and cannot be deleted at all.
    /// </remarks>
    public Task DeleteAsync(
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }

    /// <summary>Deletes a group together with its members' assignments.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="auth">
    /// What to authorise with; a service token when omitted. It needs
    /// <c>iam.assignment_manage</c> as well as <c>iam.group_manage</c>.
    /// </param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// One call where <see cref="RemoveAllMembersAsync"/> followed by
    /// <see cref="DeleteAsync"/> takes two. The members lose whatever the group
    /// granted them. The system groups <see cref="DeleteAsync"/> names still
    /// answer <c>400</c> and stay.
    /// </remarks>
    public Task DeleteWithMembersAsync(
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}",
                Auth = Defaults.Service(auth),
                Query = [new("forceDelete", "true")],
            },
            cancellationToken);
    }

    /// <summary>Lists a group's access controls.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>What the group grants, before it reaches any particular member.</remarks>
    public async Task<IReadOnlyList<AccessControlQueryDocument>> ListAccessControlsAsync(
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}/access-controls",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListAccessControlQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];
    }

    /// <summary>Lists a group's members.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<IReadOnlyList<AssignmentQueryDocument>> ListMembersAsync(
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}/users",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.ListAssignmentQueryDocument,
            cancellationToken).ConfigureAwait(false) ?? [];
    }

    /// <summary>Adds a member to a group.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="assignment">Who to add.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// The B2B call: this is how a company's people are put into a group, and
    /// there is nothing equivalent on the customer services.
    /// </remarks>
    public async Task<AssignmentIdResponse?> AddMemberAsync(
        string groupId,
        AssignmentCreateRequest assignment,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);
        ArgumentNullException.ThrowIfNull(assignment);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Post,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}/users",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    assignment,
                    IamJsonContext.Default.AssignmentCreateRequest),
            },
            IamJsonContext.Default.AssignmentIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Puts one user of a given kind in a group.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="userType">The kind of user, for example a customer or an employee.</param>
    /// <param name="userId">The user.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// Not an overload of <see cref="AddMemberAsync(string, AssignmentCreateRequest, AuthContext, CancellationToken)"/>,
    /// and not only because the analyzer forbids two overloads with optional
    /// parameters: this is a <c>PUT</c> at the member's own address, so
    /// repeating it changes nothing, while adding by request body creates an
    /// assignment each time.
    /// </remarks>
    public Task AssignMemberAsync(
        string groupId,
        string userType,
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userType);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Put,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}/users"
                    + $"/{Uri.EscapeDataString(userType)}/{Uri.EscapeDataString(userId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }

    /// <summary>Removes one member from a group.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="userId">The user.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// Takes no user type, unlike adding — Emporix asymmetry, not an omission
    /// here.
    /// </remarks>
    public Task RemoveMemberAsync(
        string groupId,
        string userId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}/users"
                    + $"/{Uri.EscapeDataString(userId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }

    /// <summary>Empties a group.</summary>
    /// <param name="groupId">The group id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task RemoveAllMembersAsync(
        string groupId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(groupId)}/users",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }
}

/// <summary>
/// Access controls — a role granted on a resource.
/// </summary>
/// <remarks>
/// Reached through <see cref="IamService.AccessControls"/>. Emporix creates
/// these through templates rather than directly, which is why there is no create
/// here: an access control is upserted at its own address.
/// </remarks>
public sealed class IamAccessControlOperations
{
    private readonly EmporixHttpClient _http;
    private readonly string _tenant;

    internal IamAccessControlOperations(EmporixHttpClient http, string tenant)
    {
        _http = http;
        _tenant = tenant;
    }

    private string BasePath => $"/iam/{_tenant}/access-controls";

    /// <summary>Fetches one page of access controls.</summary>
    /// <param name="pageNumber">The page number, counting from 1.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<PaginatedItems<AccessControlQueryDocument>> ListAsync(
        int pageNumber = 1,
        int pageSize = 60,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        return await _http.SendPageAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = BasePath,
                Auth = Defaults.Service(auth),
                Query = IamService.Paging(pageNumber, pageSize),
            },
            IamJsonContext.Default.ListAccessControlQueryDocument,
            pageNumber,
            pageSize,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Fetches an access control.</summary>
    /// <param name="accessControlId">The access control id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<AccessControlQueryDocument?> GetAsync(
        string accessControlId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessControlId);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Get,
                Path = $"{BasePath}/{Uri.EscapeDataString(accessControlId)}",
                Auth = Defaults.Service(auth),
            },
            IamJsonContext.Default.AccessControlQueryDocument,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Grants or replaces an access control.</summary>
    /// <param name="accessControlId">The access control id.</param>
    /// <param name="accessControl">What is granted.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <remarks>
    /// Takes effect on the holder's next call, not on their next sign-in.
    /// </remarks>
    public async Task<AccessControlIdResponse?> UpsertAsync(
        string accessControlId,
        AccessControlUpsertRequest accessControl,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessControlId);
        ArgumentNullException.ThrowIfNull(accessControl);

        return await _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Put,
                Path = $"{BasePath}/{Uri.EscapeDataString(accessControlId)}",
                Auth = Defaults.Service(auth),
                Content = EmporixJsonContent.Create(
                    accessControl,
                    IamJsonContext.Default.AccessControlUpsertRequest),
            },
            IamJsonContext.Default.AccessControlIdResponse,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Revokes an access control.</summary>
    /// <param name="accessControlId">The access control id.</param>
    /// <param name="auth">What to authorise with; a service token when omitted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task DeleteAsync(
        string accessControlId,
        AuthContext auth = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessControlId);

        return _http.SendAsync(
            new EmporixRequest
            {
                Method = HttpMethod.Delete,
                Path = $"{BasePath}/{Uri.EscapeDataString(accessControlId)}",
                Auth = Defaults.Service(auth),
            },
            cancellationToken);
    }
}
