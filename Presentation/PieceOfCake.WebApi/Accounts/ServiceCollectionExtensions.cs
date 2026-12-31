using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.DAL;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Accounts;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registering and signing in, with a cookie for the web app or a token for the mobile app.
    /// </summary>
    public static IServiceCollection AddAccounts(this IServiceCollection services)
    {
        services
            .AddIdentityApiEndpoints<User>(options =>
            {
                // Checked when someone registers or changes their password. Existing passwords keep working.
                options.Password.RequiredLength = 6;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Tokens.EmailConfirmationTokenProvider = EmailCodeProvider.Name;
                options.Tokens.PasswordResetTokenProvider = EmailCodeProvider.Name;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<PocDbContext>()
            .AddErrorDescriber<AccountErrors>()
            .AddTokenProvider<EmailCodeProvider>(EmailCodeProvider.Name);

        // The browser only sends the cookie to the API. Otherwise the pages and files of the web app would have to read it too,
        // which needs the database, and people would look at an empty page until that wakes up.
        services.ConfigureApplicationCookie(options => options.Cookie.Path = "/api");

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<AccountEmails>();

        // Without the name, the keys only work for an app that runs from the same folder.
        services.AddDataProtection()
            .SetApplicationName("PieceOfCake")
            .PersistKeysToDbContext<PocDbContext>();

        // .NET loads the keys before the app answers its first request. While the free database sleeps,
        // that takes so long that Azure restarts the app. Without this service, the first sign-in loads them.
        services.Remove(services.Single(x => x.ImplementationType?.Name == "DataProtectionHostedService"));

        // Locks every endpoint without its own rule, so a new one can't be left open by accident.
        // [AllowAnonymous] opens one for everybody.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            // Who may do what. The reasons are in docs/users.md. Administrators have the claims through their role,
            // except the one to take that role away from others.
            .AddPolicy(Policies.ManageMeasureUnits, policy => policy.RequireClaim(Claims.CanEdit, Claims.Yes))
            .AddPolicy(Policies.ManageMealTypes, policy => policy.RequireClaim(Claims.CanEdit, Claims.Yes))
            .AddPolicy(Policies.ReviewDishes, policy => policy.RequireClaim(Claims.CanReview, Claims.Yes))
            .AddPolicy(Policies.ManageUsers, policy => policy.RequireRole(Roles.Admin))
            .AddPolicy(Policies.ManageAdmins, policy => policy.RequireRole(Roles.Admin).RequireClaim(Claims.CanManageAdmin, Claims.Yes));

        return services;
    }
}
