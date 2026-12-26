using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using comandaAPI.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;

namespace comandaAPI.Tests.IntegrationTests;

public class AllowedIpsTests
{
    private const string ShopIp = "203.0.113.10";
    private const string OtherIp = "198.51.100.7";
    private const string BlockedMessage =
        $"Acesso não permitido nesta rede. Seu IP: {OtherIp}. Fale com o administrador.";

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/app.js")]
    [InlineData("/nao-existe")]
    public async Task Page_FromAnotherNetwork_MustShowOnlyTheMessage(string path)
    {
        await using var factory = new ComandaApiFactory().WithSetting("AllowedIps", ShopIp);

        var response = await factory.CreateHttpsClient(OtherIp).GetAsync(path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"<p>{BlockedMessage}</p>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_FromAnotherNetwork_MustRejectTheCorrectPassword()
    {
        await using var factory = new ComandaApiFactory().WithSetting("AllowedIps", ShopIp);

        var response = await LoginAsync(factory.CreateHttpsClient(OtherIp));

        await AssertBlockedApiAsync(response);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    // The phone leaves the Wi-Fi with the page open and the session still valid.
    [Fact]
    public async Task OpenSession_WhenTheNetworkChanges_MustBeBlocked()
    {
        await using var factory = new ComandaApiFactory().WithSetting("AllowedIps", ShopIp);
        var client = factory.CreateHttpsClient(ShopIp);
        (await LoginAsync(client)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/user-logged")).StatusCode);

        client.DefaultRequestHeaders.Remove(RemoteIpFilter.Header);
        client.DefaultRequestHeaders.Add(RemoteIpFilter.Header, OtherIp);

        await AssertBlockedApiAsync(await client.PostAsJsonAsync("/api/comanda", new { text = "1 açaí" }));
        await AssertBlockedApiAsync(await client.PostAsync("/api/auth/refresh", null));
    }

    [Fact]
    public async Task AllowedNetwork_MustStillRequireLogin()
    {
        await using var factory = new ComandaApiFactory().WithSetting("AllowedIps", ShopIp);
        var client = factory.CreateHttpsClient(ShopIp);

        Assert.Contains("id=\"loginScreen\"", await client.GetStringAsync("/"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/user-logged")).StatusCode);
    }

    [Theory]
    [InlineData("203.0.113.10, 198.51.100.7", "198.51.100.7", HttpStatusCode.OK)]
    [InlineData("203.0.113.10", "203.0.113.11", HttpStatusCode.Forbidden)]
    [InlineData("203.0.113.10", "::ffff:203.0.113.10", HttpStatusCode.OK)]
    [InlineData("203.0.113.10", "::ffff:203.0.113.11", HttpStatusCode.Forbidden)]
    [InlineData("203.0.113.0/24", "203.0.113.99", HttpStatusCode.OK)]
    [InlineData("203.0.113.0/24", "203.0.114.1", HttpStatusCode.Forbidden)]
    [InlineData("2001:db8:0:1::10", "2001:db8:0:1:ffff::99", HttpStatusCode.OK)]
    [InlineData("2001:db8:0:1::10", "2001:db8:0:2::10", HttpStatusCode.Forbidden)]
    public async Task Access_MustDependOnTheList(string allowedIps, string remoteIp, HttpStatusCode expected)
    {
        await using var factory = new ComandaApiFactory().WithSetting("AllowedIps", allowedIps);

        var response = await factory.CreateHttpsClient(remoteIp).GetAsync("/");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Access_WhenTheForwardedAddressIsForged_MustStayBlocked()
    {
        await using var factory = new ComandaApiFactory().WithSetting("AllowedIps", ShopIp);
        var client = factory.CreateHttpsClient(OtherIp);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", ShopIp);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",")]
    [InlineData("203.0.113")]
    [InlineData("203.0.113.10/33")]
    [InlineData("203.0.113.10;198.51.100.7")]
    [InlineData("203.0.113.10,loja")]
    public void Startup_InProduction_MustRejectAMissingOrInvalidList(string allowedIps)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => RequiredSettings.Validate(Settings(allowedIps), Environment(Environments.Production)));

        Assert.StartsWith("Configuração inválida: 'AllowedIps' ", exception.Message);
    }

    [Fact]
    public void Startup_InDevelopment_MustNotRequireTheList() =>
        RequiredSettings.Validate(Settings(string.Empty), Environment(Environments.Development));

    // Everything else is valid, so only the list can stop the startup.
    private static IConfiguration Settings(string allowedIps) =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GroqApiKey"] = "chave-falsa",
                ["Admin:Username"] = "admin",
                ["Admin:Password"] = "senha",
                ["JWT:SecretKey"] = new string('x', 32),
                ["ConnectionStrings:Comanda"] = $"Data Source={Path.Combine(Path.GetTempPath(), "unused.db")}",
                ["AllowedIps"] = allowedIps
            })
            .Build();

    private static IHostEnvironment Environment(string name) =>
        Mock.Of<IHostEnvironment>(environment => environment.EnvironmentName == name);

    // The login screen reads "message" and the order screen reads "Message".
    private static async Task AssertBlockedApiAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(BlockedMessage, body.GetProperty("message").GetString());
        Assert.Equal(BlockedMessage, body.GetProperty("Message").GetString());
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/auth/login", new
        {
            username = ComandaApiFactory.AdminUsername,
            password = ComandaApiFactory.AdminPassword
        });
}
