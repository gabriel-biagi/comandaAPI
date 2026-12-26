using comandaAPI.Infrastructure.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace comandaAPI.Infrastructure.Data;

public static class DatabaseCheck
{
    /// <summary>
    /// Stops the startup when the database is missing or has pending migrations. Without this check,
    /// SQLite would create an empty file at a wrong path and the users would seem to be gone.
    /// </summary>
    public static async Task EnsureUpToDateAsync(ComandaDbContext context)
    {
        var pendingMigrations = await context.Database.GetPendingMigrationsAsync();

        if (!pendingMigrations.Any())
            return;

        var path = Path.GetFullPath(context.Database.GetDbConnection().DataSource);
        var problem = File.Exists(path) ? "está desatualizado" : "não foi encontrado";

        throw new InvalidOperationException(
            $"O banco de dados '{path}' {problem}. Confira 'ConnectionStrings:Comanda' e aplique as migrations: " +
            "'dotnet ef database update' em desenvolvimento ou o 'efbundle' em produção.");
    }
}
