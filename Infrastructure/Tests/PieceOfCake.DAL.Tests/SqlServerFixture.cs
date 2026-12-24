using Testcontainers.MsSql;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Runs one SQL Server container, shared by all test classes in the collection because it is slow to start.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    // Keep the same image as docker-compose.yml.
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync () => _container.StartAsync();

    public Task DisposeAsync () => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
