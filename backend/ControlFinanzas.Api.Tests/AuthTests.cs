using System.Net;
using System.Net.Http.Json;

namespace ControlFinanzas.Api.Tests;

public sealed class AuthTests
{
    [Fact]
    public async Task Health_is_anonymous_and_protected_routes_require_login()
    {
        using var factory = new TestAppFactory();
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);

        var accounts = await client.GetAsync("/api/accounts");
        Assert.Equal(HttpStatusCode.Unauthorized, accounts.StatusCode);
    }

    [Fact]
    public async Task Login_me_and_logout_flow()
    {
        using var factory = new TestAppFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var invalid = await client.PostAsJsonAsync("/api/auth/login", new { email = TestAppFactory.Email, password = "wrong" });
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        var invalidBody = await invalid.Content.ReadFromJsonAsync<ErrorBody>(TestAppFactory.JsonOptions);
        Assert.Equal("INVALID_CREDENTIALS", invalidBody!.Code);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = TestAppFactory.Email, password = TestAppFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var me = await client.GetFromJsonAsync<MeBody>("/api/auth/me", TestAppFactory.JsonOptions);
        Assert.Equal(TestAppFactory.Email, me!.Email);

        var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var meAfter = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfter.StatusCode);
    }

    private sealed record ErrorBody(string Code, string Message);
    private sealed record MeBody(string Email);
}
