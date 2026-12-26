using System.Net;
using System.Text.Json;

namespace comandaAPI.Tests.IntegrationTests;

/// <summary>
/// Answers in place of Groq, one configured answer per request. The last one repeats.
/// </summary>
public class FakeGroqHandler(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
{
    public List<string> Requests { get; } = [];

    public static Func<HttpResponseMessage> Status(HttpStatusCode status, string body = "{}") =>
        () => new HttpResponseMessage(status) { Content = new StringContent(body) };

    /// <summary>A 200 answer whose message has the given content.</summary>
    public static Func<HttpResponseMessage> Content(string? content) =>
        Status(HttpStatusCode.OK, JsonSerializer.Serialize(
            new { choices = new[] { new { message = new { content } } } }));

    public static Func<HttpResponseMessage> Comanda() => Content(
        """
        {
          "Nome": "Maria",
          "Pedidos": [{ "Item": "Açaí", "Tamanho": "500ml", "Acompanhamentos": ["Granola"] }],
          "Valor": "25,00", "FormaDePagamento": "Pix", "Endereço": "Rua X, 10"
        }
        """);

    public static Func<HttpResponseMessage> Throws(Exception exception) => () => throw exception;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(await request.Content!.ReadAsStringAsync(cancellationToken));

        if (answers.Length == 0)
            throw new InvalidOperationException("This test did not configure an answer from Groq.");

        return answers[Math.Min(Requests.Count, answers.Length) - 1]();
    }
}
