using System.Net;

namespace comandaAPI.Tests.IntegrationTests;

public class StartupConfigurationTests
{
    [Fact]
    public async Task Startup_WhenOnlyReadmeSecretsAreSet_MustAllowLogin()
    {
        await using var factory = new ComandaApiFactory();
        var client = await factory.CreateLoggedInClientAsync();

        var response = await client.GetAsync("/api/auth/user-logged");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("GroqApiKey", "")]
    [InlineData("Admin:Username", "")]
    [InlineData("Admin:Password", "")]
    [InlineData("ConnectionStrings:Comanda", "")]
    [InlineData("ConnectionStrings:Comanda", "Data Source=comanda.db")]
    [InlineData("ConnectionStrings:Comanda", "comanda.db")]
    [InlineData("JWT:SecretKey", "")]
    [InlineData("JWT:SecretKey", "chave-curta")]
    [InlineData("JWT:ValidIssuer", "")]
    [InlineData("JWT:ValidAudience", "")]
    [InlineData("JWT:TokenValidityInMinutes", "")]
    [InlineData("JWT:TokenValidityInMinutes", "0")]
    [InlineData("JWT:RefreshTokenValidityInDays", "abc")]
    [InlineData("LoginRateLimit:MaxAttempts", "0")]
    [InlineData("LoginRateLimit:WindowInMinutes", "")]
    public async Task Startup_WhenSettingIsInvalid_MustFailNamingTheSetting(string key, string value)
    {
        await using var factory = new ComandaApiFactory().WithSetting(key, value);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateHttpsClient());

        Assert.Contains(key, exception.Message);
    }
}
