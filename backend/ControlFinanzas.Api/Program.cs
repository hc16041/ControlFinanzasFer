using System.Text.Json;
using System.Threading.RateLimiting;
using ControlFinanzas.Api.Api.Endpoints;
using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Budgets;
using ControlFinanzas.Api.Application.Calendar;
using ControlFinanzas.Api.Application.Categories;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Debts;
using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Application.Notifications;
using ControlFinanzas.Api.Application.Purchases;
using ControlFinanzas.Api.Application.Reports;
using ControlFinanzas.Api.Application.Savings;
using ControlFinanzas.Api.Application.Transactions;
using ControlFinanzas.Api.Infrastructure.Persistence;
using ControlFinanzas.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

if (args.Contains("--hash-password", StringComparer.Ordinal))
{
    PasswordHashCommand.Run();
    return;
}

if (args.Contains("--generate-vapid-keys", StringComparer.Ordinal))
{
    VapidKeyCommand.Run();
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IClock, LocalClock>();
builder.Services.AddScoped<DbInitializer>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<TransactionService>();
builder.Services.AddScoped<BudgetService>();
builder.Services.AddScoped<SavingsService>();
builder.Services.AddScoped<RecurringRuleService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<SavingsGoalService>();
builder.Services.AddScoped<DebtService>();
builder.Services.AddScoped<PurchaseService>();
builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection("Notifications"));
builder.Services.AddSingleton<IPushSender, WebPushSender>();
builder.Services.AddScoped<NotificationService>();
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<PushNotificationBackgroundService>();
}

builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
    options.UseSqlite(ResolveConnectionString(configuration, environment));
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "cf_session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            JsonSerializer.Serialize(new
            {
                code = "TOO_MANY_ATTEMPTS",
                message = "Demasiados intentos. Espera un minuto e intenta de nuevo."
            }),
            cancellationToken);
    };
    options.AddPolicy("auth-login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            AutoReplenishment = true,
            PermitLimit = 5,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            Window = TimeSpan.FromMinutes(1)
        }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await initializer.InitializeAsync();
}

app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (AppException exception) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = exception.StatusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { code = exception.Code, message = exception.Message });
    }
    catch (BadHttpRequestException) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            code = "INVALID_REQUEST",
            message = "La solicitud no es válida."
        });
    }
    catch (JsonException) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            code = "INVALID_JSON",
            message = "El cuerpo de la solicitud no es válido."
        });
    }
    catch (Exception exception) when (!context.Response.HasStarted)
    {
        app.Logger.LogError(exception, "Unhandled error.");
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            code = "INTERNAL_ERROR",
            message = "Ocurrió un error inesperado."
        });
    }
});

var staticFileContentTypes = new FileExtensionContentTypeProvider();
staticFileContentTypes.Mappings[".webmanifest"] = "application/manifest+json";

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = staticFileContentTypes,
    OnPrepareResponse = context =>
    {
        var name = context.File.Name;
        if (name is "index.html" or "manifest.webmanifest" or "sw.js" or "registerSW.js"
            || name.StartsWith("workbox-", StringComparison.Ordinal))
        {
            context.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        }
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/health/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
{
    var ready = await db.Database.CanConnectAsync(cancellationToken);
    return ready
        ? Results.Ok(new { status = "ready" })
        : Results.Json(
            new { code = "DB_UNAVAILABLE", message = "La base de datos no está disponible." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.MapAuthEndpoints();
app.MapAccountEndpoints();
app.MapCategoryEndpoints();
app.MapTransactionEndpoints();
app.MapBudgetEndpoints();
app.MapSavingsEndpoints();
app.MapCalendarEndpoints();
app.MapReportEndpoints();
app.MapGoalEndpoints();
app.MapDebtEndpoints();
app.MapNotificationEndpoints();
app.MapPurchaseEndpoints();

app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/health"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { code = "NOT_FOUND", message = "Recurso no encontrado." });
        return;
    }

    var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
    var indexPath = Path.Combine(webRoot, "index.html");
    if (!File.Exists(indexPath))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    await context.Response.SendFileAsync(indexPath);
});

app.Run();

static string ResolveConnectionString(IConfiguration configuration, IHostEnvironment environment)
{
    var configured = configuration.GetConnectionString("Default");
    if (!string.IsNullOrWhiteSpace(configured))
    {
        EnsureSqliteDirectory(configured, environment);
        return configured;
    }

    var dataDirectory = Path.Combine(environment.ContentRootPath, "data");
    Directory.CreateDirectory(dataDirectory);
    return $"Data Source={Path.Combine(dataDirectory, "control-finanzas.db")}";
}

static void EnsureSqliteDirectory(string connectionString, IHostEnvironment environment)
{
    try
    {
        var sqlite = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(sqlite.DataSource) || sqlite.DataSource == ":memory:")
        {
            return;
        }

        var fullPath = Path.IsPathRooted(sqlite.DataSource)
            ? sqlite.DataSource
            : Path.Combine(environment.ContentRootPath, sqlite.DataSource);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
    catch (ArgumentException)
    {
        // Let EF Core surface an invalid connection string with its own error.
    }
}

public partial class Program;
