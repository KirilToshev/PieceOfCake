using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Gives each test its own database in the shared container, set up with the same registration as the Web API.
/// Every <see cref="NewUnitOfWork"/> has a new context, so data is really read back from the database.
/// </summary>
/// <remarks>
/// The databases are not dropped, because they disappear with the container.
/// </remarks>
[Collection(SqlServerCollection.Name)]
public abstract class DatabaseTests : IAsyncLifetime
{
    private readonly ServiceProvider _services;

    protected DatabaseTests (SqlServerFixture sqlServer)
    {
        var connectionString = new SqlConnectionStringBuilder(sqlServer.ConnectionString)
        {
            InitialCatalog = $"Test_{Guid.NewGuid():N}"
        }.ConnectionString;

        _services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton<IResources, Resources>()
            .AddDataAccess(connectionString)
            .BuildServiceProvider();
    }

    protected IResources Resources => _services.GetRequiredService<IResources>();

    // The scope is not disposed here: disposing the unit of work disposes its context.
    protected IUnitOfWork NewUnitOfWork () =>
        _services.CreateScope().ServiceProvider.GetRequiredService<IUnitOfWork>();

    protected PocDbContext NewContext () =>
        _services.CreateScope().ServiceProvider.GetRequiredService<PocDbContext>();

    public async Task InitializeAsync ()
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PocDbContext>().Database.MigrateAsync();
        CurrentUser = await AddUser("owner@example.com");
    }

    /// <summary>
    /// The owner of what the tests create. A real account, because the database checks that it exists.
    /// </summary>
    protected TestUser CurrentUser { get; private set; } = null!;

    protected async Task<TestUser> AddUser (string email)
    {
        var normalizedEmail = email.ToUpperInvariant();
        var user = new User
        {
            Id = Guid.NewGuid(), UserName = email, NormalizedUserName = normalizedEmail, Email = email, NormalizedEmail = normalizedEmail
        };
        await using var context = NewContext();
        context.Add(user);
        await context.SaveChangesAsync();
        return new TestUser(user.Id);
    }

    protected record TestUser (Guid Id, bool IsAdmin = false, bool CanEdit = false, bool CanReview = false) : ICurrentUser;

    public async Task DisposeAsync () => await _services.DisposeAsync();
}
