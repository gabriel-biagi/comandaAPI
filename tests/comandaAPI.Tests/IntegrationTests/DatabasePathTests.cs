using System.Net;
using comandaAPI.Infrastructure.Configuration;
using comandaAPI.Infrastructure.Data.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;

namespace comandaAPI.Tests.IntegrationTests;

public sealed class DatabasePathTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("comanda testes ");

    private string DatabasePath => Path.Combine(_folder.FullName, "comanda.db");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task Startup_MustUseTheConfiguredDatabase()
    {
        await using (var context = CreateContext())
            await context.Database.MigrateAsync();

        await using (var factory = new ComandaApiFactory().WithDatabaseFile(DatabasePath))
        {
            var client = await factory.CreateLoggedInClientAsync();
            var response = await client.GetAsync("/api/auth/user-logged");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        await using (var context = CreateContext())
            Assert.Equal(ComandaApiFactory.AdminUsername, (await context.Users.SingleAsync()).UserName);
    }

    [Fact]
    public async Task Startup_WhenDatabaseIsMissing_MustNameThePathAndNotCreateIt()
    {
        await using var factory = new ComandaApiFactory().WithDatabaseFile(DatabasePath);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateHttpsClient());

        Assert.Contains($"'{DatabasePath}' não foi encontrado", exception.Message);
        Assert.Empty(_folder.GetFiles());
    }

    [Fact]
    public async Task Startup_WhenMigrationsArePending_MustNameThePathAndNotChangeIt()
    {
        await File.WriteAllBytesAsync(DatabasePath, []);
        await using var factory = new ComandaApiFactory().WithDatabaseFile(DatabasePath);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateHttpsClient());

        Assert.Contains($"'{DatabasePath}' está desatualizado", exception.Message);
        Assert.Equal(0, new FileInfo(DatabasePath).Length);
    }

    [Fact]
    public void RelativePath_MustBeAcceptedInDevelopment()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GroqApiKey"] = "chave-falsa",
                ["Admin:Username"] = "admin",
                ["Admin:Password"] = "senha",
                ["JWT:SecretKey"] = new string('x', 32),
                ["AllowedIps"] = "203.0.113.10"
            })
            .Build();

        RequiredSettings.Validate(configuration, Environment(Environments.Development));

        Assert.Throws<InvalidOperationException>(
            () => RequiredSettings.Validate(configuration, Environment(Environments.Production)));
    }

    private static IHostEnvironment Environment(string name) =>
        Mock.Of<IHostEnvironment>(environment => environment.EnvironmentName == name);

    private ComandaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ComandaDbContext>()
            .UseSqlite($"Data Source={DatabasePath};Pooling=False").Options);
}
