using System.Net.Http.Json;
using comandaAPI.Infrastructure.Data.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace comandaAPI.Tests.IntegrationTests;

/// <summary>
/// Hosts the real API in Production mode on an in-memory SQLite database created by the
/// versioned migrations. Only the secrets listed in the README are provided here: everything
/// else must come from the tracked appsettings.json.
/// </summary>
public class ComandaApiFactory : WebApplicationFactory<Program>
{
    public const string AdminUsername = "admin_teste";
    public const string AdminPassword = "Teste#Local123";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    private readonly Dictionary<string, string> _settings = new()
    {
        ["GroqApiKey"] = "chave-falsa",
        ["JWT:SecretKey"] = "chave-de-teste-local-com-mais-de-32-bytes",
        ["Admin:Username"] = AdminUsername,
        ["Admin:Password"] = AdminPassword,
        // Required in Production, but not used: the in-memory database replaces it.
        ["ConnectionStrings:Comanda"] = $"Data Source={Path.Combine(Path.GetTempPath(), "unused.db")}",
        // Required in Production. Accepts every address: only AllowedIpsTests restricts it.
        ["AllowedIps"] = "0.0.0.0/0,::/0"
    };

    public LogCollector Logs { get; } = new();

    private bool _useDatabaseFile;
    private HttpMessageHandler _groqHandler = new FakeGroqHandler();

    public ComandaApiFactory()
    {
        _connection.Open();

        using var context = CreateContext();
        context.Database.Migrate();
    }

    public ComandaApiFactory WithSetting(string key, string value)
    {
        _settings[key] = value;
        return this;
    }

    /// <summary>Uses the database file from the settings, as in production, instead of the in-memory one.</summary>
    public ComandaApiFactory WithDatabaseFile(string path)
    {
        _useDatabaseFile = true;
        // Without pooling, the file is released as soon as the host stops.
        return WithSetting("ConnectionStrings:Comanda", $"Data Source={path};Pooling=False");
    }

    /// <summary>Replaces the network, so no test ever reaches the real Groq API.</summary>
    public ComandaApiFactory WithGroq(HttpMessageHandler handler)
    {
        _groqHandler = handler;
        return this;
    }

    public ComandaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ComandaDbContext>().UseSqlite(_connection).Options);

    // Auth cookies are Secure outside Development, so the client must use HTTPS.
    public HttpClient CreateHttpsClient(string? remoteIp = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        if (remoteIp is not null)
            client.DefaultRequestHeaders.Add(RemoteIpFilter.Header, remoteIp);

        return client;
    }

    public async Task<HttpClient> CreateLoggedInClientAsync(
        string username = AdminUsername,
        string password = AdminPassword)
    {
        var client = CreateHttpsClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");

        foreach (var (key, value) in _settings)
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter, RemoteIpFilter>();
            services.AddSingleton<ILoggerProvider>(Logs);

            if (!_useDatabaseFile)
            {
                services.RemoveAll<DbContextOptions<ComandaDbContext>>();
                services.AddDbContext<ComandaDbContext>(options => options.UseSqlite(_connection));
            }

            services.AddHttpClient(string.Empty).ConfigurePrimaryHttpMessageHandler(() => _groqHandler);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _connection.Dispose();
    }
}
