using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Core.Common.Persistence;

namespace PieceOfCake.DAL;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess (this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<PocDbContext>(options =>
            options.UseSqlServer(connectionString, sqlServer => sqlServer
                // Azure SQL can refuse connections for a moment while a paused database resumes.
                .EnableRetryOnFailure()
                // Dishes and menus load several collections, which would multiply the rows of a single query.
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
