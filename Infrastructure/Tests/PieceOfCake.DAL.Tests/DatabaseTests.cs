using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Gives each test its own in-memory SQLite database.
/// Names ignore case, like the default collation of SQL Server.
/// Every <see cref="NewUnitOfWork"/> has a new context, so data is really read back from the database.
/// </summary>
public abstract class DatabaseTests : IDisposable
{
    protected static readonly IResources Resources = new ServiceCollection()
        .AddLogging()
        .AddLocalization()
        .AddSingleton<IResources, Resources>()
        .BuildServiceProvider()
        .GetRequiredService<IResources>();

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected DatabaseTests ()
    {
        _connection.Open();
        using var context = NewContext();
        using var command = _connection.CreateCommand();
        command.CommandText = context.Database.GenerateCreateScript()
            .Replace("\"Name\" TEXT NOT NULL", "\"Name\" TEXT COLLATE NOCASE NOT NULL");
        command.ExecuteNonQuery();
    }

    protected PocDbContext NewContext () => new(
        new DbContextOptionsBuilder<PocDbContext>()
            .UseSqlite(_connection, sqlite => sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .Options,
        Resources);

    protected UnitOfWork NewUnitOfWork () => new(NewContext());

    public void Dispose ()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}
