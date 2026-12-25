using System.Text;

namespace comandaAPI.Infrastructure.Configuration;

public static class RequiredSettings
{
    // HS256 rejects keys shorter than 256 bits, but only when the first token is generated.
    private const int MinimumSecretKeyBytes = 32;

    private static readonly string[] RequiredKeys =
    [
        "GroqApiKey",
        "Admin:Username",
        "Admin:Password",
        "JWT:SecretKey",
        "JWT:ValidIssuer",
        "JWT:ValidAudience"
    ];

    private static readonly string[] PositiveIntegerKeys =
    [
        "JWT:TokenValidityInMinutes",
        "JWT:RefreshTokenValidityInDays"
    ];

    /// <summary>
    /// Stops the startup when a required setting is missing or invalid, listing every problem at once.
    /// </summary>
    public static void Validate(IConfiguration configuration)
    {
        var errors = new List<string>();

        foreach (var key in RequiredKeys)
        {
            if (string.IsNullOrWhiteSpace(configuration[key]))
                errors.Add($"'{key}' não foi configurado.");
        }

        foreach (var key in PositiveIntegerKeys)
        {
            if (!int.TryParse(configuration[key], out var value) || value <= 0)
                errors.Add($"'{key}' deve ser um número inteiro maior que zero.");
        }

        var secretKey = configuration["JWT:SecretKey"];
        if (!string.IsNullOrWhiteSpace(secretKey) &&
            Encoding.UTF8.GetByteCount(secretKey) < MinimumSecretKeyBytes)
        {
            errors.Add($"'JWT:SecretKey' deve ter pelo menos {MinimumSecretKeyBytes} bytes.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Configuração inválida: {string.Join(" ", errors)} " +
                "Use 'dotnet user-secrets' em desenvolvimento ou variáveis de ambiente em produção (ex.: JWT__SecretKey).");
        }
    }
}
