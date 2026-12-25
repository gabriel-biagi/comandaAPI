using comandaAPI.Infrastructure.Data.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace comandaAPI.Tests.IntegrationTests;

public class MigrationTests
{
    [Fact]
    public async Task Migrate_WhenDatabaseIsEmpty_MustCreateSchema()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync();

        Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync());
        Assert.Equal(0, await context.Users.CountAsync());
        Assert.Equal(0, await context.Roles.CountAsync());
        Assert.Equal(0, await context.RefreshTokens.CountAsync());
    }

    [Fact]
    public void Migrations_MustMatchCurrentModel()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var context = CreateContext(connection);

        Assert.False(
            context.Database.HasPendingModelChanges(),
            "The model changed since the last migration. Run 'dotnet ef migrations add'.");
    }

    private static ComandaDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<ComandaDbContext>().UseSqlite(connection).Options);
}
