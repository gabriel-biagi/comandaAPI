using comandaAPI.Models.DTOs.Request;

namespace comandaAPI.Tests.IntegrationTests;

public class FrontendTests
{
    [Fact]
    public async Task Root_MustOpenTheLoginPage()
    {
        await using var factory = new ComandaApiFactory();

        var response = await factory.CreateHttpsClient().GetAsync("/");

        response.EnsureSuccessStatusCode();
        Assert.Contains("id=\"loginScreen\"", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task AppJs_MustCallApiOnSameOrigin()
    {
        await using var factory = new ComandaApiFactory();

        var script = await factory.CreateHttpsClient().GetStringAsync("/app.js");

        Assert.DoesNotContain("http://", script);
        Assert.DoesNotContain("https://", script);
    }

    [Fact]
    public async Task AppJs_MustUseTheSameTextLimitAsTheServer()
    {
        await using var factory = new ComandaApiFactory();

        var script = await factory.CreateHttpsClient().GetStringAsync("/app.js");

        Assert.Contains($"const LIMITE_TEXTO = {ComandaRequest.MaxTextLength};", script);
    }

    // Order data comes from customer messages, so it must never be parsed as HTML.
    [Fact]
    public async Task AppJs_MustNotBuildHtmlFromStrings()
    {
        await using var factory = new ComandaApiFactory();

        var script = await factory.CreateHttpsClient().GetStringAsync("/app.js");

        Assert.DoesNotContain("innerHTML", script);
        Assert.DoesNotContain("insertAdjacentHTML", script);
        Assert.DoesNotContain("onclick=", script);
    }

    [Fact]
    public async Task IndexHtml_MustSendContentSecurityPolicyThatBlocksInlineScripts()
    {
        await using var factory = new ComandaApiFactory();

        var response = await factory.CreateHttpsClient().GetAsync("/index.html");

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", policy);
        Assert.DoesNotContain("unsafe-inline", policy);

        // Inline styles and handlers would be silently blocked by the policy above.
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("style=", html);
        Assert.DoesNotContain("onclick=", html);
    }
}
