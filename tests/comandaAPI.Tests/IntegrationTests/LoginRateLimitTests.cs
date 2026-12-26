using System.Net;
using System.Net.Http.Json;
using comandaAPI.Infrastructure.Configuration;
using comandaAPI.Models.DTOs.Response;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace comandaAPI.Tests.IntegrationTests;

public class LoginRateLimitTests
{
    private const int MaxAttempts = 10;
    private const string ShopIp = "203.0.113.10";

    [Fact]
    public async Task Login_AfterTheLimit_MustRejectEvenTheCorrectPassword()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient(ShopIp);
        await UseAllAttemptsAsync(client);

        var response = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(body!.Success);
        Assert.Equal("Muitas tentativas de login. Aguarde até 15 minutos e tente novamente.", body.Message);
    }

    [Fact]
    public async Task Login_MustCountCorrectPasswordsToo()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient(ShopIp);

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client)).StatusCode);
    }

    [Theory]
    [InlineData("203.0.113.10", "203.0.113.11", HttpStatusCode.OK)]
    [InlineData("::ffff:203.0.113.10", "::ffff:203.0.113.11", HttpStatusCode.OK)]
    [InlineData("::ffff:203.0.113.10", "203.0.113.10", HttpStatusCode.TooManyRequests)]
    [InlineData("2001:db8:0:1::10", "2001:db8:0:2::10", HttpStatusCode.OK)]
    [InlineData("2001:db8:0:1::10", "2001:db8:0:1:ffff::99", HttpStatusCode.TooManyRequests)]
    public async Task Login_WhenAnotherAddressIsBlocked_MustDependOnTheNetwork(
        string blockedIp,
        string otherIp,
        HttpStatusCode expected)
    {
        await using var factory = new ComandaApiFactory();
        await UseAllAttemptsAsync(factory.CreateHttpsClient(blockedIp));

        var response = await LoginAsync(factory.CreateHttpsClient(otherIp));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Login_WhenTheForwardedAddressIsForged_MustStayBlocked()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient(ShopIp);
        await UseAllAttemptsAsync(client);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.7");

        var response = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    // The staff shares the network with whoever reached the limit and must be able to keep working.
    [Fact]
    public async Task Refresh_WhenLoginIsBlocked_MustKeepExistingSession()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient(ShopIp);
        (await LoginAsync(client)).EnsureSuccessStatusCode();
        await UseAllAttemptsAsync(factory.CreateHttpsClient(ShopIp), MaxAttempts - 1);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client)).StatusCode);

        for (var request = 0; request < MaxAttempts + 1; request++)
        {
            var response = await client.PostAsync("/api/auth/refresh", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Login_MustLogTheAddressOnlyWhenBlocked()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient(ShopIp);
        await UseAllAttemptsAsync(client);
        Assert.DoesNotContain(factory.Logs.Messages, message => message.Contains(ShopIp));

        await LoginAsync(client);

        Assert.Equal(
            $"Login blocked by the attempt limit for IP {ShopIp}",
            Assert.Single(factory.Logs.Messages, message => message.Contains(ShopIp)));
    }

    // Uses its own small API because the real limit is configured in minutes.
    [Fact]
    public async Task Limit_WhenTheWindowEnds_MustAcceptNewAttempts()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddLoginRateLimit(maxAttempts: 1, window: TimeSpan.FromSeconds(2));
        await using var app = builder.Build();
        app.UseRateLimiter();
        app.MapPost("/", () => Results.Ok()).RequireRateLimiting(LoginRateLimit.PolicyName);
        await app.StartAsync();
        var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/", null)).StatusCode);

        await Task.Delay(TimeSpan.FromSeconds(3));

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/", null)).StatusCode);
    }

    // Unknown users, so the account lockout does not interfere.
    private static async Task UseAllAttemptsAsync(HttpClient client, int attempts = MaxAttempts)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            var response = await LoginAsync(client, $"nao_existe_{attempt}");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private static Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string username = ComandaApiFactory.AdminUsername) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password = ComandaApiFactory.AdminPassword });
}
