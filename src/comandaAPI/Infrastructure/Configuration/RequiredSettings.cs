using System.Text;
using Microsoft.Data.Sqlite;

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
        "ConnectionStrings:Comanda",
        "JWT:SecretKey",
        "JWT:ValidIssuer",
        "JWT:ValidAudience"
    ];

    private static readonly string[] PositiveIntegerKeys =
    [
        "JWT:TokenValidityInMinutes",
        "JWT:RefreshTokenValidityInDays",
        "LoginRateLimit:MaxAttempts",
        "LoginRateLimit:WindowInMinutes"
    ];

    /// <summary>
    /// Stops the startup when a required setting is missing or invalid, listing every problem at once.
    /// </summary>
    public static void Validate(IConfiguration configuration, IHostEnvironment environment)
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

        var connectionString = configuration.GetConnectionString("Comanda");
        if (!string.IsNullOrWhiteSpace(connectionString) &&
            !environment.IsDevelopment() &&
            !HasFullPath(connectionString))
        {
            errors.Add(
                "'ConnectionStrings:Comanda' deve ter o caminho completo do banco, fora da pasta do programa " +
                @"(ex.: Data Source=C:\comanda\comanda.db ou Data Source=/var/lib/comanda/comanda.db).");
        }

        // Without the list everyone would be accepted, so only Development may leave it out.
        var allowedIps = configuration[AllowedIps.SettingKey];
        if (string.IsNullOrWhiteSpace(allowedIps))
        {
            if (!environment.IsDevelopment())
                errors.Add($"'{AllowedIps.SettingKey}' não foi configurado.");
        }
        else if (!AllowedIps.TryParse(allowedIps, out _))
        {
            errors.Add(
                $"'{AllowedIps.SettingKey}' deve ter IPs completos ou faixas, separados por vírgula " +
                "(ex.: 203.0.113.10,198.51.100.0/24).");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Configuração inválida: {string.Join(" ", errors)} " +
                "Use 'dotnet user-secrets' em desenvolvimento ou variáveis de ambiente em produção (ex.: JWT__SecretKey).");
        }
    }

    // A relative path depends on the folder where the API is started, and the default one is inside
    // the published folder, which is replaced on every update.
    private static bool HasFullPath(string connectionString)
    {
        try
        {
            return Path.IsPathFullyQualified(new SqliteConnectionStringBuilder(connectionString).DataSource);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
