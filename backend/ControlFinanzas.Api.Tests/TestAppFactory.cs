using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ControlFinanzas.Api.Tests;

public sealed class TestAppFactory : WebApplicationFactory<Program>
{
    public const string Email = "owner@example.test";
    public const string Password = "test1234";

    private static readonly Lazy<string> LazyPasswordHash =
        new(() => Infrastructure.Security.PasswordHashing.Hash(Password));

    private readonly bool _seedDefaults;
    private readonly Dictionary<string, string?> _extraSettings;
    private readonly TimeProvider? _timeProvider;

    public string DbPath { get; } = Path.Combine(
        Path.GetTempPath(),
        "control-finanzas-tests",
        $"{Guid.NewGuid():N}.db");

    public TestAppFactory(
        bool seedDefaults = false,
        Dictionary<string, string?>? extraSettings = null,
        TimeProvider? timeProvider = null)
    {
        _seedDefaults = seedDefaults;
        _extraSettings = extraSettings ?? [];
        _timeProvider = timeProvider;
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        if (_timeProvider is not null)
        {
            builder.ConfigureServices(services =>
                Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<TimeProvider>(
                    services,
                    _timeProvider));
        }

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = $"Data Source={DbPath}",
                ["Seed:Defaults"] = _seedDefaults ? "true" : "false",
                ["Auth:Email"] = Email,
                ["Auth:PasswordHash"] = LazyPasswordHash.Value,
                ["Finance:TimeZone"] = "America/El_Salvador"
            };
            foreach (var pair in _extraSettings)
            {
                values[pair.Key] = pair.Value;
            }

            configuration.AddInMemoryCollection(values);
        });
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        TryDelete(DbPath);
        TryDelete($"{DbPath}-shm");
        TryDelete($"{DbPath}-wal");
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
