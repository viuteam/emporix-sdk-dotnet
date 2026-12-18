using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viu.Emporix.CustomerModels;

namespace Viu.Emporix.Tests;

public class CustomerServiceTests
{
    private static readonly AuthContext SignedIn = AuthContext.Customer("customer-token");

    private static CustomerService Create(StubHttpMessageHandler handler, DefaultTokenProvider? anonymousLogin = null)
    {
        IOptions<EmporixOptions> options = Options.Create(new EmporixOptions { Tenant = "acme" });

        return new CustomerService(
            new EmporixHttpClient(new HttpClient(handler), options),
            options,
            anonymousLogin ?? TokenProvider(new StubHttpMessageHandler(HttpStatusCode.OK, "{}")));
    }

    /// <summary>A token supply whose anonymous endpoint is <paramref name="tokenEndpoint"/>.</summary>
    private static DefaultTokenProvider TokenProvider(
        StubHttpMessageHandler tokenEndpoint,
        Action<EmporixOptions>? configure = null,
        ILoggerFactory? loggerFactory = null)
    {
        EmporixOptions options = new() { Tenant = "acme" };
        options.Credentials.Storefront = new EmporixStorefrontCredentials { ClientId = "public-id" };
        configure?.Invoke(options);

        return new DefaultTokenProvider(
            new HttpClient(tokenEndpoint),
            Options.Create(options),
            (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<DefaultTokenProvider>());
    }

    /// <summary>Answers every anonymous login with a session of its own, numbered by call.</summary>
    private static StubHttpMessageHandler AnonymousEndpoint()
        => new((_, call) => StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            $$"""{"access_token":"anon-{{call}}","refresh_token":"refresh-{{call}}","sessionId":"session-{{call}}","expires_in":3600}"""));

    private static string Uri(StubHttpMessageHandler handler, int index = 0)
        => handler.RequestUris[index].PathAndQuery;

    private static CustomerLogin Credentials()
        => new() { Email = "a@b.co", Password = "secret" };

    // ---------- Reading a session ----------

    [Fact]
    public void A_session_is_read_from_snake_case_fields()
    {
        CustomerSession session = CustomerService.ParseSession(
            """
            {"access_token":"t","saas_token":"s","refresh_token":"r","session_id":"sess","expires_in":3600}
            """,
            "login");

        Assert.Equal("t", session.CustomerToken);
        Assert.Equal("s", session.SaasToken);
        Assert.Equal("r", session.RefreshToken);
        Assert.Equal("sess", session.SessionId);
        Assert.Equal(3600, session.ExpiresIn);
    }

    [Fact]
    public void A_session_is_read_from_camel_case_fields_too()
    {
        // Emporix uses both spellings depending on the endpoint. Reading only one
        // would leave the token silently empty on the other half of the API.
        CustomerSession session = CustomerService.ParseSession(
            """{"accessToken":"t","saasToken":"s","refreshToken":"r","sessionId":"sess"}""",
            "login");

        Assert.Equal("t", session.CustomerToken);
        Assert.Equal("s", session.SaasToken);
        Assert.Equal("r", session.RefreshToken);
        Assert.Equal("sess", session.SessionId);
    }

    [Fact]
    public void An_expiry_given_as_a_string_is_read()
    {
        CustomerSession session = CustomerService.ParseSession(
            """{"access_token":"t","expires_in":"1800"}""",
            "login");

        Assert.Equal(1800, session.ExpiresIn);
    }

    [Fact]
    public void Absent_optional_fields_become_empty_rather_than_null()
    {
        CustomerSession session = CustomerService.ParseSession("""{"access_token":"t"}""", "login");

        Assert.Equal(string.Empty, session.SaasToken);
        Assert.Equal(string.Empty, session.RefreshToken);
        Assert.Null(session.SessionId);
        Assert.Null(session.ExpiresIn);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{}")]
    [InlineData("""{"refresh_token":"r"}""")]
    [InlineData("not json at all")]
    [InlineData("[1,2,3]")]
    public void A_response_without_a_usable_token_is_an_authentication_error(string body)
    {
        // Whatever the response looks like, the caller gets an authentication
        // error rather than a serialization failure.
        Assert.Throws<EmporixAuthenticationException>(
            () => CustomerService.ParseSession(body, "login"));
    }

    [Fact]
    public void A_session_never_prints_its_tokens()
    {
        CustomerSession session = CustomerService.ParseSession(
            """{"access_token":"secret-token","saas_token":"secret-saas","session_id":"sess"}""",
            "login");

        string text = session.ToString();

        Assert.DoesNotContain("secret-token", text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-saas", text, StringComparison.Ordinal);
        Assert.Contains("sess", text, StringComparison.Ordinal);
    }

    // ---------- Signing in ----------

    [Fact]
    public async Task Login_posts_the_credentials_anonymously()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"access_token":"t"}""");
        CustomerService customers = Create(handler);

        CustomerSession session = await customers.LoginAsync(Credentials());

        Assert.Equal("t", session.CustomerToken);
        Assert.Equal("/customer/acme/login", Uri(handler));
        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        Assert.Equal(AuthKind.Anonymous, auth.Kind);
    }

    [Fact]
    public async Task Login_can_carry_the_visitors_anonymous_token()
    {
        // That is how Emporix moves a guest cart into the new session.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"access_token":"t"}""");
        CustomerService customers = Create(handler);

        await customers.LoginAsync(Credentials(), AuthContext.Raw("guest-token"));

        // The stub sits below the authentication handler, so the header is not
        // set here — what matters is that the context reaches the chain intact.
        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        Assert.Equal(AuthKind.Raw, auth.Kind);
        Assert.Equal("guest-token", auth.Token);
    }

    [Fact]
    public async Task Rejected_credentials_surface_as_an_authentication_error()
    {
        StubHttpMessageHandler handler = new(
            HttpStatusCode.Unauthorized,
            """{"message":"Bad credentials"}""");
        CustomerService customers = Create(handler);

        await Assert.ThrowsAsync<EmporixAuthenticationException>(async () =>
            await customers.LoginAsync(Credentials()));
    }

    [Fact]
    public async Task Renewal_sends_the_refresh_token_as_a_query_parameter()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"access_token":"t2"}""");
        CustomerService customers = Create(handler);

        CustomerSession session = await customers.RefreshSessionAsync("r1");

        Assert.Equal("t2", session.CustomerToken);
        Assert.Equal(HttpMethod.Get, handler.RequestMethods[0]);
        Assert.Equal("/customer/acme/refreshauthtoken?refreshToken=r1", Uri(handler));
        Assert.Equal(string.Empty, handler.RequestBodies[0]);
        // Emporix omits the saas token on renewal.
        Assert.Equal(string.Empty, session.SaasToken);
    }

    // ---------- Acting for the signed-in customer ----------

    [Fact]
    public async Task The_own_profile_requires_the_customers_own_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"c1"}""");
        CustomerService customers = Create(handler);

        await Assert.ThrowsAsync<EmporixConfigurationException>(async () =>
            await customers.GetMeAsync(AuthContext.Service()));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task A_raw_token_is_accepted_as_a_customer_token()
    {
        // That is how an externally issued customer token reaches the SDK.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"c1"}""");
        CustomerService customers = Create(handler);

        Customer? me = await customers.GetMeAsync(AuthContext.Raw("external"));

        Assert.Equal("c1", me?.Id);
    }

    [Fact]
    public async Task Signup_runs_anonymously()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"c1"}""");
        CustomerService customers = Create(handler);

        await customers.SignUpAsync(new CustomerSignup { Email = "a@b.co", Password = "secret" });

        Assert.Equal("/customer/acme/signup", Uri(handler));
        handler.LastRequest!.Options.TryGetValue(EmporixRequestOptions.Auth, out AuthContext auth);
        Assert.Equal(AuthKind.Anonymous, auth.Kind);
    }

    [Fact]
    public async Task Signup_sends_the_credentials_and_the_owning_site_on_the_top_level()
    {
        // The body used to be the profile type, which has neither email nor
        // password — the two fields the specification requires.
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"c1"}""");
        CustomerService customers = Create(handler);

        await customers.SignUpAsync(new CustomerSignup
        {
            Email = "a@b.co",
            Password = "secret",
            SiteCode = "ch",
            CustomerDetails = new CustomerUpdateDto { FirstName = "Ada" },
        });

        string body = handler.RequestBodies[0];
        Assert.StartsWith("""{"email":"a@b.co","password":"secret",""", body, StringComparison.Ordinal);
        Assert.Contains("\"siteCode\":\"ch\"", body, StringComparison.Ordinal);
        Assert.Contains("""
            "customerDetails":{"firstName":"Ada"
            """, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_profile_without_a_preferred_site_does_not_send_one()
    {
        // The specification declares preferredSite with default main, and the
        // generator used to initialise the property with it. Since
        // customerAccountScope SITE, a preferredSite that differs from the
        // owning site is a 400, so an unset one must stay out of the body.
        StubHttpMessageHandler handler = new(HttpStatusCode.Created, """{"id":"c1"}""");
        CustomerService customers = Create(handler);

        await customers.SignUpAsync(new CustomerSignup
        {
            Email = "a@b.co",
            Password = "secret",
            SiteCode = "ch",
            CustomerDetails = new CustomerUpdateDto(),
        });
        await customers.UpdateMeAsync(new Customer { FirstName = "Ada" }, SignedIn);

        Assert.DoesNotContain("preferredSite", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.DoesNotContain("preferredSite", handler.RequestBodies[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Signin_omits_the_site_unless_one_is_given()
    {
        // In TENANT scope a siteCode is answered with 401, in SITE scope its
        // absence is — so it must appear exactly when the caller set it.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"access_token":"t"}""");
        CustomerService customers = Create(handler);

        await customers.LoginAsync(Credentials());
        await customers.LoginAsync(new CustomerLogin { Email = "a@b.co", Password = "secret", SiteCode = "ch" });

        Assert.DoesNotContain("siteCode", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"siteCode\":\"ch\"", handler.RequestBodies[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_password_reset_is_requested_anonymously()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.RequestPasswordResetAsync("a@b.co");

        Assert.Equal("/customer/acme/password/reset", Uri(handler));
        Assert.Equal("""{"email":"a@b.co"}""", handler.RequestBodies[0]);
    }

    [Fact]
    public async Task A_password_reset_names_the_site_in_the_site_field()
    {
        // This body calls it site; login and the activation resend call it siteCode.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.RequestPasswordResetAsync("a@b.co", site: "ch");

        Assert.Equal("""{"email":"a@b.co","site":"ch"}""", handler.RequestBodies[0]);
    }

    [Fact]
    public async Task The_activation_resend_carries_the_owning_site_when_given()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.ResendActivationAsync("a@b.co");
        await customers.ResendActivationAsync("a@b.co", siteCode: "ch");

        Assert.Equal("/customer/acme/signup/optin/refresh_token", Uri(handler));
        Assert.Equal("""{"email":"a@b.co"}""", handler.RequestBodies[0]);
        Assert.Equal("""{"email":"a@b.co","siteCode":"ch"}""", handler.RequestBodies[1]);
    }

    [Fact]
    public async Task A_token_exchange_sends_the_site_as_a_query_parameter_when_given()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"access_token":"t"}""");
        CustomerService customers = Create(handler);

        await customers.ExchangeTokenAsync("ext", config: "kc");
        await customers.ExchangeTokenAsync("ext", config: "kc", siteCode: "ch");

        Assert.Equal("/customer/acme/exchangeauthtoken?subjectAccessToken=ext&config=kc", Uri(handler, 0));
        Assert.Equal("/customer/acme/exchangeauthtoken?subjectAccessToken=ext&config=kc&siteCode=ch", Uri(handler, 1));
    }

    [Fact]
    public async Task Logout_still_requires_the_customers_own_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await Assert.ThrowsAsync<EmporixConfigurationException>(() => customers.LogoutAsync(AuthContext.Anonymous()));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Logout_with_a_raw_token_names_that_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.LogoutAsync(AuthContext.Raw("raw/token+1"));

        Assert.Equal("/customer/acme/logout?accessToken=raw%2Ftoken%2B1", Uri(handler));
    }

    // ---------- An anonymous session per call ----------

    [Fact]
    public async Task Every_started_anonymous_session_is_a_new_one()
    {
        StubHttpMessageHandler endpoint = AnonymousEndpoint();
        using DefaultTokenProvider tokens = TokenProvider(
            endpoint,
            o => o.Credentials.Storefront!.Context = new EmporixStorefrontContext { Currency = "CHF", SiteCode = "main" });
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        AnonymousSession first = await customers.StartAnonymousSessionAsync();
        AnonymousSession second = await customers.StartAnonymousSessionAsync();

        Assert.Equal(2, endpoint.CallCount);
        Assert.Equal(("anon-1", "session-1"), (first.AccessToken, first.SessionId));
        Assert.Equal(("anon-2", "session-2"), (second.AccessToken, second.SessionId));
        Assert.All(endpoint.RequestMethods, method => Assert.Equal(HttpMethod.Get, method));
        Assert.All(endpoint.RequestUris, uri => Assert.Equal(
            "/customerlogin/auth/anonymous/login?tenant=acme&client_id=public-id&currency=CHF&siteCode=main",
            uri.PathAndQuery));
    }

    [Fact]
    public async Task Starting_a_session_leaves_the_cached_anonymous_session_alone()
    {
        StubHttpMessageHandler endpoint = AnonymousEndpoint();
        using DefaultTokenProvider tokens = TokenProvider(endpoint);
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        AnonymousSession cached = await tokens.GetAnonymousSessionAsync();
        AnonymousSession started = await customers.StartAnonymousSessionAsync();
        AnonymousSession cachedAgain = await tokens.GetAnonymousSessionAsync();

        Assert.Same(cached, cachedAgain);
        Assert.Equal("session-2", started.SessionId);
        Assert.Equal(2, endpoint.CallCount);
    }

    [Fact]
    public async Task A_started_session_does_not_become_the_cached_one()
    {
        StubHttpMessageHandler endpoint = AnonymousEndpoint();
        using DefaultTokenProvider tokens = TokenProvider(endpoint);
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        AnonymousSession started = await customers.StartAnonymousSessionAsync();
        AnonymousSession cached = await tokens.GetAnonymousSessionAsync();

        Assert.Equal("anon-1", started.AccessToken);
        Assert.Equal("anon-2", cached.AccessToken);
    }

    [Fact]
    public async Task A_started_session_never_borrows_the_cached_session_id()
    {
        // The shared request falls back to the previous session id when Emporix
        // sends none: right for a renewal, wrong for a session of its own.
        StubHttpMessageHandler endpoint = new((_, call) => StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            call == 1
                ? """{"access_token":"anon-1","sessionId":"session-1","expires_in":3600}"""
                : """{"access_token":"anon-2","expires_in":3600}"""));
        using DefaultTokenProvider tokens = TokenProvider(endpoint);
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        await tokens.GetAnonymousSessionAsync();
        AnonymousSession started = await customers.StartAnonymousSessionAsync();

        Assert.Equal(string.Empty, started.SessionId);
    }

    [Fact]
    public async Task Starting_a_session_without_storefront_credentials_throws()
    {
        StubHttpMessageHandler endpoint = AnonymousEndpoint();
        using DefaultTokenProvider tokens = TokenProvider(endpoint, o => o.Credentials.Storefront = null);
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        EmporixConfigurationException failure =
            await Assert.ThrowsAsync<EmporixConfigurationException>(() => customers.StartAnonymousSessionAsync());

        Assert.Equal(
            "The call requires an anonymous token, but Credentials.Storefront is not set.",
            failure.Message);
        Assert.Equal(0, endpoint.CallCount);
    }

    [Fact]
    public async Task A_rejected_anonymous_login_is_an_authentication_failure()
    {
        StubHttpMessageHandler endpoint = new(HttpStatusCode.BadRequest, """{"message":"Unknown client_id"}""");
        using DefaultTokenProvider tokens = TokenProvider(endpoint);
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        EmporixAuthenticationException failure =
            await Assert.ThrowsAsync<EmporixAuthenticationException>(() => customers.StartAnonymousSessionAsync());

        Assert.Equal(HttpStatusCode.BadRequest, failure.StatusCode);
        Assert.Contains("Unknown client_id", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_started_session_shows_its_tokens_neither_in_ToString_nor_in_the_log()
    {
        CapturingLoggerProvider log = new();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(
            builder => builder.AddProvider(log).SetMinimumLevel(LogLevel.Trace));
        using DefaultTokenProvider tokens = TokenProvider(AnonymousEndpoint(), loggerFactory: loggerFactory);
        CustomerService customers = Create(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"), tokens);

        AnonymousSession session = await customers.StartAnonymousSessionAsync();

        // Something was logged about this very session, so the checks below look
        // at real lines rather than at nothing.
        Assert.Contains(log.Lines, line => line.Contains("session-1", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Lines, line => line.Contains("anon-1", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Lines, line => line.Contains("refresh-1", StringComparison.Ordinal));
        Assert.DoesNotContain("anon-1", session.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("refresh-1", session.ToString(), StringComparison.Ordinal);
    }

    // ---------- Addresses ----------

    [Fact]
    public async Task Addresses_hang_off_the_signed_in_customer()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """[{"id":"a1"}]""");
        CustomerService customers = Create(handler);

        IReadOnlyList<AddressDto> addresses = await customers.Addresses.ListAsync(SignedIn);

        Assert.Single(addresses);
        Assert.Equal("/customer/acme/me/addresses", Uri(handler));
    }

    [Fact]
    public async Task Addresses_refuse_a_service_token()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        CustomerService customers = Create(handler);

        await Assert.ThrowsAsync<EmporixConfigurationException>(async () =>
            await customers.Addresses.ListAsync(AuthContext.Service()));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task An_address_is_addressed_by_id()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.Addresses.DeleteAsync("a1", SignedIn);

        Assert.Equal("/customer/acme/me/addresses/a1", Uri(handler));
    }

    [Fact]
    public async Task Empty_arguments_are_rejected()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "{}");
        CustomerService customers = Create(handler);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await customers.RefreshSessionAsync(" "));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await customers.Addresses.DeleteAsync("", SignedIn));
        Assert.Equal(0, handler.CallCount);
    }

    // ---------- Profile, password and tags ----------

    [Fact]
    public async Task Updating_the_profile_patches()
    {
        // The endpoint routes PATCH only; a PUT is a 404 dressed up as a bug
        // report about «updates not saving».
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"c1"}""");
        CustomerService customers = Create(handler);

        await customers.UpdateMeAsync(new Customer(), SignedIn);

        Assert.Equal(HttpMethod.Patch, handler.RequestMethods[0]);
        Assert.Equal("/customer/acme/me", Uri(handler));
    }

    [Fact]
    public async Task Changing_a_password_sends_both_of_them()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.ChangePasswordAsync("old-one", "new-one", SignedIn);

        Assert.Equal("/customer/acme/password/change", Uri(handler));
        Assert.Contains("old-one", handler.RequestBodies[0], StringComparison.Ordinal);
        Assert.Contains("new-one", handler.RequestBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tags_travel_comma_separated()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.Addresses.AddTagsAsync("a1", ["BILLING", "SHIPPING"], SignedIn);

        Assert.Equal(
            "/customer/acme/me/addresses/a1/tags?tags=BILLING%2CSHIPPING",
            Uri(handler));
    }

    [Fact]
    public async Task No_tags_is_rejected_before_the_request()
    {
        // An empty list would send tags= and clear nothing, silently.
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await customers.Addresses.RemoveTagsAsync("a1", [], SignedIn));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task An_address_update_patches_too()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """{"id":"a1"}""");
        CustomerService customers = Create(handler);

        await customers.Addresses.UpdateAsync(
            "a1",
            new AddressUpdateDto(),
            SignedIn);

        Assert.Equal(HttpMethod.Patch, handler.RequestMethods[0]);
    }

    [Fact]
    public async Task Confirming_a_sign_up_carries_the_token_in_the_path()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.NoContent, string.Empty);
        CustomerService customers = Create(handler);

        await customers.ConfirmSignUpAsync("tok en/1");

        Assert.Equal("/customer/acme/signup/optin/tok%20en%2F1", Uri(handler));
    }
}
