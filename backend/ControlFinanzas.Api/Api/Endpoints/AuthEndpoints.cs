using System.Security.Claims;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ControlFinanzas.Api.Api.Endpoints;

public sealed record LoginRequest(string? Email, string? Password);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapPost("/login", Login).RequireRateLimiting("auth-login").AllowAnonymous();
        group.MapPost("/logout", Logout).RequireAuthorization();
        group.MapGet("/me", Me).RequireAuthorization();
    }

    private static async Task<IResult> Login(LoginRequest request, HttpContext context, IConfiguration configuration)
    {
        var configuredEmail = configuration["Auth:Email"]?.Trim();
        var configuredHash = configuration["Auth:PasswordHash"]?.Trim();
        if (string.IsNullOrWhiteSpace(configuredEmail) || string.IsNullOrWhiteSpace(configuredHash))
        {
            throw new AppException(
                "AUTH_NOT_CONFIGURED",
                "El acceso no está configurado. Define Auth__Email y Auth__PasswordHash.",
                500);
        }

        var suppliedEmail = request.Email?.Trim() ?? string.Empty;
        var suppliedPassword = request.Password ?? string.Empty;
        var emailMatches = string.Equals(suppliedEmail, configuredEmail, StringComparison.OrdinalIgnoreCase);

        var passwordMatches = false;
        if (!string.IsNullOrEmpty(suppliedPassword))
        {
            try
            {
                passwordMatches = PasswordHashing.Verify(suppliedPassword, configuredHash);
            }
            catch (Exception)
            {
                passwordMatches = false;
            }
        }

        if (!emailMatches || !passwordMatches)
        {
            throw new AppException("INVALID_CREDENTIALS", "Correo o contraseña incorrectos.", 401);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "owner"),
            new(ClaimTypes.Email, configuredEmail)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
            });

        return Results.Ok(new { email = configuredEmail });
    }

    private static async Task Logout(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private static IResult Me(ClaimsPrincipal user) =>
        Results.Ok(new { email = user.FindFirstValue(ClaimTypes.Email) ?? string.Empty });
}
