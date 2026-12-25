using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace comandaAPI.Tests.IntegrationTests;

public class LoginLockoutTests
{
    private const int MaxFailedAttempts = 5;

    [Fact]
    public async Task Login_AfterMaxFailedAttempts_MustRejectCorrectPassword()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient();
        await FailLoginAsync(client, MaxFailedAttempts);

        var response = await LoginAsync(client, ComandaApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Login_WhenLockoutExpires_MustAcceptCorrectPassword()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient();
        await FailLoginAsync(client, MaxFailedAttempts);

        await using var context = factory.CreateContext();
        var admin = await context.Users.SingleAsync();
        Assert.InRange(
            admin.LockoutEnd!.Value,
            DateTimeOffset.UtcNow.AddMinutes(4),
            DateTimeOffset.UtcNow.AddMinutes(5));
        admin.LockoutEnd = DateTimeOffset.UtcNow.AddSeconds(-1);
        await context.SaveChangesAsync();

        var response = await LoginAsync(client, ComandaApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_WhenSucceedsBeforeLimit_MustResetFailedAttempts()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient();

        for (var round = 0; round < 2; round++)
        {
            await FailLoginAsync(client, MaxFailedAttempts - 1);

            var response = await LoginAsync(client, ComandaApiFactory.AdminPassword);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Login_WhenRejected_MustNotRevealTheReason()
    {
        await using var factory = new ComandaApiFactory();
        var client = factory.CreateHttpsClient();

        var unknownUser = await LoginAsync(client, "errada", "nao_existe");
        var wrongPassword = await LoginAsync(client, "errada");
        await FailLoginAsync(client, MaxFailedAttempts - 1);
        var lockedOut = await LoginAsync(client, ComandaApiFactory.AdminPassword);

        var expectedBody = await unknownUser.Content.ReadAsStringAsync();
        foreach (var response in new[] { unknownUser, wrongPassword, lockedOut })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(expectedBody, await response.Content.ReadAsStringAsync());
        }
    }

    // Otherwise anyone could disconnect the staff just by typing wrong passwords.
    [Fact]
    public async Task Refresh_WhenAccountIsLockedOut_MustKeepExistingSession()
    {
        await using var factory = new ComandaApiFactory();
        var loggedInClient = await factory.CreateLoggedInClientAsync();
        await FailLoginAsync(factory.CreateHttpsClient(), MaxFailedAttempts);

        var response = await loggedInClient.PostAsync("/api/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task FailLoginAsync(HttpClient client, int times)
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            var response = await LoginAsync(client, "errada");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private static Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string password,
        string username = ComandaApiFactory.AdminUsername) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password });
}
