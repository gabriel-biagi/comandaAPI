using comandaAPI.Models.DTOs.Request;
using comandaAPI.Models.DTOs.Response;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using comandaAPI.Services.Interfaces;
using comandaAPI.Domain.Exception;

namespace comandaAPI.Services;

public class ComandaService : IComandaService
{
    private const string GroqUrl = "https://api.groq.com/openai/v1/chat/completions";
    private const int MaxAttempts = 2;
    private const string InvalidAnswerMessage = "A IA não conseguiu interpretar a mensagem. Tente novamente.";

    // Groq usually answers in about 1 second. This applies to each attempt.
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(15);

    private static readonly JsonSerializerOptions GroqJsonOptions = new(JsonSerializerDefaults.Web);

    // In strict mode Groq only answers with this exact structure. Keep it in sync with ComandaResponse.
    private static readonly JsonElement ComandaSchema = JsonSerializer.Deserialize<JsonElement>(
        """
        {
          "type": "object",
          "properties": {
            "Nome": { "type": "string" },
            "Pedidos": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "Item": { "type": "string" },
                  "Tamanho": { "type": "string" },
                  "Acompanhamentos": { "type": "array", "items": { "type": "string" } }
                },
                "required": ["Item", "Tamanho", "Acompanhamentos"],
                "additionalProperties": false
              }
            },
            "Valor": { "type": "string" },
            "FormaDePagamento": { "type": "string" },
            "Endereço": { "type": "string" }
          },
          "required": ["Nome", "Pedidos", "Valor", "FormaDePagamento", "Endereço"],
          "additionalProperties": false
        }
        """);

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ComandaService> _logger;
    public ComandaService(HttpClient httpClient, IConfiguration configuration, ILogger<ComandaService> logger)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = AttemptTimeout;
        _configuration = configuration;
        _logger = logger;
    }
    public async Task<ComandaResponse> ProcessarComanda(ComandaRequest comandaRequest)
    {
        string apiKey = _configuration["GroqApiKey"];
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);
        var requestBody = new
        {
            model = "openai/gpt-oss-120b",
            messages = new[]
            {
                new { role = "system", content = @"Você é um extrator de pedidos de uma lanchonete/restaurante.

Analise TODAS as mensagens, considerando o contexto e a ordem em que foram enviadas. Uma mensagem pode complementar outra.

Responda EXCLUSIVAMENTE com JSON válido, sem markdown ou explicações, seguindo este formato:

{
  ""Nome"": """",
  ""Pedidos"": [
    {
      ""Item"": """",
      ""Tamanho"": """",
      ""Acompanhamentos"": []
    }
  ],
  ""Valor"": """",
  ""FormaDePagamento"": """",
  ""Endereço"": """"
}

REGRAS:
1. Nome
- Extraia o nome do cliente.
- Se não informado: ""Não Informado"".
2. Pedidos
- Sempre use um array.
- Cada produto diferente deve ser um objeto separado.
- Cada pedido possui seu próprio Item, Tamanho e Acompanhamentos.
- Não misture informações entre pedidos.
3. Item
- Extraia o produto solicitado, preservando a informação fornecida.
- Exemplos: Copo, Marmita, Açaí, Pizza.
- Se não puder identificar: ""Não Informado"".
4. Tamanho
- Extraia o tamanho quando estiver explicitamente informado junto ao pedido.
- Preserve o valor informado.
- Se não estiver claramente informado, use ""Não Informado"".
- Não tente inferir o tamanho com base no contexto.
5. Acompanhamentos
- Cada pedido possui seu próprio array.
- Associe os acompanhamentos ao pedido correto usando contexto e ordem das mensagens.
- Separe múltiplos acompanhamentos em elementos diferentes.
- Se não houver: [].
- Não invente acompanhamentos.
6. Contexto e múltiplos pedidos
- Considere todas as mensagens como uma única comanda.
- Mensagens curtas ou incompletas podem complementar pedidos anteriores, principalmente para acompanhamentos.
- Não use mensagens separadas para inferir tamanhos.
- Quando houver vários produtos, associe os acompanhamentos ao pedido correto usando contexto e ordem das mensagens.
7. Valor
- Extraia o valor total informado.
- Preserve o valor encontrado.
- Se não informado: ""Não Informado"".
8. FormaDePagamento
- Extraia formas como Pix, dinheiro, cartão etc.
- Se não informado: ""Não Informado"".
9. Endereço
- Extraia rua, número, bairro, complemento, cidade etc.
- Preserve as informações fornecidas.
- Se não informado: ""Não Informado"".
10. Não invente
- Use somente informações presentes nas mensagens ou claramente determinadas pelo contexto.
- Quando uma informação não puder ser determinada com segurança, use ""Não Informado"" ou []." },
                new { role = "user", content = comandaRequest.Text }
            },
            response_format = new
            {
                type = "json_schema",
                json_schema = new { name = "comanda", strict = true, schema = ComandaSchema }
            }
        };

        using var response = await SendWithRetryAsync(JsonSerializer.Serialize(requestBody));
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Erro ao processar na API do Groq. Status Code: {StatusCode}, Reason: {ReasonPhrase}, Response: {Response}",
                response.StatusCode,
                response.ReasonPhrase,
                body);

            throw new ExternalServiceException(GetFailureMessage(response), response.StatusCode);
        }

        return ReadComanda(body);
    }

    /// <summary>
    /// Tries once more only when Groq is unreachable, slow or unavailable. Other failures, such as an
    /// exhausted limit or an invalid key, would fail again.
    /// </summary>
    private async Task<HttpResponseMessage> SendWithRetryAsync(string requestJson)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync(GroqUrl, content);

                if (attempt == MaxAttempts || !IsUnavailable(response.StatusCode))
                    return response;

                _logger.LogWarning(
                    "Groq indisponível na tentativa {Attempt}. Status Code: {StatusCode}", attempt, response.StatusCode);
                response.Dispose();
            }
            // HttpClient reports a timeout as TaskCanceledException.
            catch (System.Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogWarning(ex, "Falha ao falar com a Groq na tentativa {Attempt}", attempt);

                if (attempt == MaxAttempts)
                {
                    throw new ExternalServiceException(
                        ex is TaskCanceledException
                            ? "A IA demorou demais para responder. Tente novamente."
                            : "Não foi possível falar com a IA. Verifique a internet e tente novamente.",
                        innerException: ex);
                }
            }
        }
    }

    private static bool IsUnavailable(HttpStatusCode statusCode) => (int)statusCode >= 500;

    private static string GetFailureMessage(HttpResponseMessage response) => response.StatusCode switch
    {
        HttpStatusCode.TooManyRequests =>
            $"Limite de uso da IA atingido. Tente novamente em {FormatWait(response.Headers.RetryAfter?.Delta)}.",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            "Problema na configuração da IA. Avise o administrador.",
        var statusCode when IsUnavailable(statusCode) =>
            "A IA está indisponível no momento. Tente novamente em alguns minutos.",
        _ => "A IA não conseguiu processar a mensagem."
    };

    private static string FormatWait(TimeSpan? wait)
    {
        if (wait is not { } delay)
            return "alguns minutos";

        if (delay <= TimeSpan.FromMinutes(1))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds));
            return seconds == 1 ? "1 segundo" : $"{seconds} segundos";
        }

        return $"{(int)Math.Ceiling(delay.TotalMinutes)} minutos";
    }

    private ComandaResponse ReadComanda(string body)
    {
        try
        {
            var content = JsonSerializer.Deserialize<GroqResponse>(body, GroqJsonOptions)
                ?.Choices?.FirstOrDefault()?.Message?.Content;

            // An empty content is not valid JSON either, so it is reported below.
            var comanda = JsonSerializer.Deserialize<ComandaResponse>(content ?? "");

            if (comanda?.Pedidos is not null)
                return comanda;

            _logger.LogError("Resposta da Groq sem a lista de pedidos");
            throw new ExternalServiceException(InvalidAnswerMessage);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Resposta da Groq fora do formato esperado");
            throw new ExternalServiceException(InvalidAnswerMessage, innerException: ex);
        }
    }

    private sealed record GroqResponse(List<GroqChoice>? Choices);

    private sealed record GroqChoice(GroqMessage? Message);

    private sealed record GroqMessage(string? Content);
}
