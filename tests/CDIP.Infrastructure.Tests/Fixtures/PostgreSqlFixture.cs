using CDIP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace CDIP.Infrastructure.Tests.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container =
        new PostgreSqlBuilder("postgres:17.12")
            .WithDatabase("cdip_test_db")
            .WithUsername("test_user")
            .WithPassword("test_password")
            .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var dbContext = CreateDbContext();

        await dbContext.Database.MigrateAsync();
    }

    public CDIPDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<CDIPDbContext>()
                .UseNpgsql(_container.GetConnectionString())
                .Options;

        return new CDIPDbContext(options);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}