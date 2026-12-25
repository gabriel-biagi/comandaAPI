using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace comandaAPI.Tests.IntegrationTests;

public class AuthSessionTests
{
    private const string EmployeeUsername = "funcionario1";
    private const string EmployeePassword = "Func#Local123";
    private const string NewPassword = "Nova#Local456";

    [Fact]
    public async Task Login_MustStoreOnlyTheRefreshTokenHash()
    {
        await using var factory = new ComandaApiFactory();
        var session = await LoginAsync(factory);
        await using var context = factory.CreateContext();

        var storedToken = (await context.RefreshTokens.SingleAsync()).HashedToken;

        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session.RefreshToken)));
        Assert.Equal(expectedHash, storedToken);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshAsync(factory, storedToken));
    }

    [Fact]
    public async Task Refresh_MustReplaceTheRefreshToken()
    {
        await using var factory = new ComandaApiFactory();
        var session = await LoginAsync(factory);

        var response = await session.Client.PostAsync("/api/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var newToken = GetRefreshToken(response);
        Assert.NotEqual(session.RefreshToken, newToken);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshAsync(factory, session.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, await RefreshAsync(factory, newToken));
    }

    [Fact]
    public async Task Logout_MustEndTheUserSessionsOnEveryDevice()
    {
        await using var factory = new ComandaApiFactory();
        var phone = await LoginAsync(factory);
        var tablet = await LoginAsync(factory);
        var computer = await LoginAsync(factory);
        await RegisterEmployeeAsync(phone.Client);
        var employee = await LoginAsync(factory, EmployeeUsername, EmployeePassword);

        var response = await tablet.Client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        foreach (var session in new[] { phone, tablet, computer })
            Assert.Equal(HttpStatusCode.Unauthorized, await RefreshAsync(factory, session.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, await RefreshAsync(factory, employee.RefreshToken));
    }

    [Fact]
    public async Task ChangePassword_MustEndEverySessionAndRequireTheNewPassword()
    {
        await using var factory = new ComandaApiFactory();
        var current = await LoginAsync(factory);
        var other = await LoginAsync(factory);

        var response = await ChangePasswordAsync(current.Client, ComandaApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshAsync(factory, current.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshAsync(factory, other.RefreshToken));
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await current.Client.GetAsync("/api/auth/user-logged")).StatusCode);
        await Assert.ThrowsAsync<HttpRequestException>(() => LoginAsync(factory));
        await LoginAsync(factory, password: NewPassword);
    }

    [Fact]
    public async Task ChangePassword_WhenCurrentPasswordIsWrong_MustKeepSessions()
    {
        await using var factory = new ComandaApiFactory();
        var session = await LoginAsync(factory);

        var response = await ChangePasswordAsync(session.Client, "errada");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await RefreshAsync(factory, session.RefreshToken));
    }

    private sealed record Session(HttpClient Client, string RefreshToken);

    private static async Task<Session> LoginAsync(
        ComandaApiFactory factory,
        string username = ComandaApiFactory.AdminUsername,
        string password = ComandaApiFactory.AdminPassword)
    {
        var client = factory.CreateHttpsClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        return new Session(client, GetRefreshToken(response));
    }

    private static string GetRefreshToken(HttpResponseMessage response)
    {
        const string prefix = "refreshToken=";
        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith(prefix));
        return Uri.UnescapeDataString(cookie[prefix.Length..cookie.IndexOf(';')]);
    }

    // Sends the token directly, as someone holding a copy would, regardless of the browser cookies.
    private static async Task<HttpStatusCode> RefreshAsync(ComandaApiFactory factory, string refreshToken)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(refreshToken)}");

        return (await client.SendAsync(request)).StatusCode;
    }

    private static async Task RegisterEmployeeAsync(HttpClient admin)
    {
        var response = await admin.PostAsJsonAsync(
            "/api/auth/register",
            new { userName = EmployeeUsername, password = EmployeePassword });
        response.EnsureSuccessStatusCode();
    }

    private static Task<HttpResponseMessage> ChangePasswordAsync(HttpClient client, string currentPassword) =>
        client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword, newPassword = NewPassword });
}
