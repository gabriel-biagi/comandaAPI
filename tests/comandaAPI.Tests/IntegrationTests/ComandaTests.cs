using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using comandaAPI.Models.DTOs.Request;

namespace comandaAPI.Tests.IntegrationTests;

public class ComandaTests
{
    private static async Task<(HttpStatusCode Status, JsonElement Body)> SendAsync(
        FakeGroqHandler groq,
        string text = "Um açaí de 500ml com granola")
    {
        await using var factory = new ComandaApiFactory().WithGroq(groq);
        var client = await factory.CreateLoggedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/comanda", new { text });

        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static async Task AssertFailureAsync(FakeGroqHandler groq, string message, int requests)
    {
        var (status, body) = await SendAsync(groq);

        Assert.Equal(HttpStatusCode.BadGateway, status);
        Assert.Equal(message, body.GetProperty("Message").GetString());
        Assert.Equal(requests, groq.Requests.Count);
    }

    [Fact]
    public async Task ValidText_MustReturnTheComandaWithASingleRequest()
    {
        var groq = new FakeGroqHandler(FakeGroqHandler.Comanda());

        var (status, body) = await SendAsync(groq);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Açaí", body.GetProperty("pedidos")[0].GetProperty("item").GetString());
        Assert.Equal("Rua X, 10", body.GetProperty("endereço").GetString());

        var request = JsonDocument.Parse(Assert.Single(groq.Requests)).RootElement;
        var format = request.GetProperty("response_format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.True(format.GetProperty("json_schema").GetProperty("strict").GetBoolean());
        Assert.Contains("Endereço", request.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [Fact]
    public async Task Anonymous_MustNotReachGroq()
    {
        var groq = new FakeGroqHandler(FakeGroqHandler.Comanda());
        await using var factory = new ComandaApiFactory().WithGroq(groq);

        var response = await factory.CreateHttpsClient().PostAsJsonAsync("/api/comanda", new { text = "Um copo" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(groq.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "Problema na configuração da IA. Avise o administrador.")]
    [InlineData(HttpStatusCode.Forbidden, "Problema na configuração da IA. Avise o administrador.")]
    [InlineData(HttpStatusCode.BadRequest, "A IA não conseguiu processar a mensagem.")]
    [InlineData(HttpStatusCode.TooManyRequests, "Limite de uso da IA atingido. Tente novamente em alguns minutos.")]
    public Task PermanentFailure_MustNotTryAgain(HttpStatusCode groqStatus, string message) =>
        AssertFailureAsync(new FakeGroqHandler(FakeGroqHandler.Status(groqStatus)), message, requests: 1);

    [Theory]
    [InlineData("1", "1 segundo")]
    [InlineData("7", "7 segundos")]
    [InlineData("60", "60 segundos")]
    [InlineData("864", "15 minutos")]
    public Task ExhaustedLimit_MustTellHowLongToWait(string retryAfter, string wait)
    {
        var groq = new FakeGroqHandler(() =>
        {
            var response = FakeGroqHandler.Status(HttpStatusCode.TooManyRequests)();
            response.Headers.Add("retry-after", retryAfter);
            return response;
        });

        return AssertFailureAsync(groq, $"Limite de uso da IA atingido. Tente novamente em {wait}.", requests: 1);
    }

    [Fact]
    public Task GroqUnavailable_MustTryOnceMore() =>
        AssertFailureAsync(
            new FakeGroqHandler(FakeGroqHandler.Status(HttpStatusCode.ServiceUnavailable)),
            "A IA está indisponível no momento. Tente novamente em alguns minutos.",
            requests: 2);

    [Fact]
    public Task NetworkFailure_MustTryOnceMoreAndHideTechnicalDetails() =>
        AssertFailureAsync(
            new FakeGroqHandler(FakeGroqHandler.Throws(new HttpRequestException("api.groq.com:443"))),
            "Não foi possível falar com a IA. Verifique a internet e tente novamente.",
            requests: 2);

    [Fact]
    public Task Timeout_MustTryOnceMore() =>
        AssertFailureAsync(
            new FakeGroqHandler(FakeGroqHandler.Throws(new TaskCanceledException())),
            "A IA demorou demais para responder. Tente novamente.",
            requests: 2);

    [Fact]
    public async Task SecondAttempt_MustReturnTheComanda()
    {
        var groq = new FakeGroqHandler(
            FakeGroqHandler.Throws(new HttpRequestException()),
            FakeGroqHandler.Comanda());

        var (status, _) = await SendAsync(groq);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(2, groq.Requests.Count);
        Assert.Equal(groq.Requests[0], groq.Requests[1]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("isto não é JSON")]
    [InlineData("""{"Nome":"A","Pedidos":[""")]
    [InlineData("""{"Nome":"A","Pedidos":[]}""")]
    [InlineData("""{"Nome":null,"Pedidos":null,"Valor":null,"FormaDePagamento":null,"Endereço":null}""")]
    public Task UnreadableContent_MustNotBecomeSuccessNorExposeDetails(string? content) =>
        AssertFailureAsync(
            new FakeGroqHandler(FakeGroqHandler.Content(content)),
            "A IA não conseguiu interpretar a mensagem. Tente novamente.",
            requests: 1);

    [Theory]
    [InlineData("""{"choices":[]}""")]
    [InlineData("{}")]
    [InlineData("<html>")]
    public Task UnreadableAnswer_MustNotExposeDetails(string body) =>
        AssertFailureAsync(
            new FakeGroqHandler(FakeGroqHandler.Status(HttpStatusCode.OK, body)),
            "A IA não conseguiu interpretar a mensagem. Tente novamente.",
            requests: 1);

    [Fact]
    public async Task UnexpectedError_MustNotExposeTheExceptionMessage()
    {
        var groq = new FakeGroqHandler(FakeGroqHandler.Throws(new InvalidOperationException("detalhe interno")));

        var (status, body) = await SendAsync(groq);

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Equal("Erro inesperado. Tente novamente.", body.GetProperty("Message").GetString());
    }

    [Fact]
    public async Task TextAtTheLimit_MustBeAccepted()
    {
        var (status, _) = await SendAsync(
            new FakeGroqHandler(FakeGroqHandler.Comanda()),
            new string('a', ComandaRequest.MaxTextLength));

        Assert.Equal(HttpStatusCode.OK, status);
    }

    [Theory]
    [InlineData(4001, "O texto pode ter no máximo 4000 caracteres.")]
    [InlineData(0, "Informe o texto do pedido.")]
    public async Task InvalidText_MustBeRefusedWithoutReachingGroq(int length, string message)
    {
        var groq = new FakeGroqHandler(FakeGroqHandler.Comanda());

        var (status, body) = await SendAsync(groq, new string('a', length));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(message, body.GetProperty("errors").GetProperty("Text")[0].GetString());
        Assert.Empty(groq.Requests);
    }
}
