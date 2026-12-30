using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess (this IServiceCollection services, string connectionString)
    {
        // Decides what the user tables look like, so the migrator and the Web API need the same values.
        services.Configure<IdentityOptions>(options =>
        {
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            options.Stores.MaxLengthForKeys = 128;
        });

        services.AddDbContext<PocDbContext>((provider, options) =>
        {
            var resources = provider.GetRequiredService<IResources>();

            options
                .UseSqlServer(connectionString, sqlServer => sqlServer
                    // Azure SQL can refuse connections for a moment while a paused database resumes.
                    .EnableRetryOnFailure()
                    // Dishes and menus load several collections, which would multiply the rows of a single query.
                    .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
                .UseAsyncSeeding((context, _, cancellationToken) =>
                    DatabaseSeeder.SeedAsync(context, resources, cancellationToken))
                // The EF Core tools and migration bundles only call the synchronous version.
                .UseSeeding((context, _) =>
                    DatabaseSeeder.SeedAsync(context, resources, CancellationToken.None).GetAwaiter().GetResult());
        });
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<UserDirectory>();

        return services;
    }
}
