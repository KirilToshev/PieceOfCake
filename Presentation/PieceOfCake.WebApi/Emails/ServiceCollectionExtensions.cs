using Azure.Identity;
using Azure.Security.KeyVault.Secrets;

namespace PieceOfCake.WebApi.Emails;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEmails (this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Email");
        services.Configure<EmailOptions>(section);
        services.AddSingleton<EmailSender>();

        // Doesn't connect yet, so the app also starts when the Key Vault has a problem.
        if (section.Get<EmailOptions>() is { KeyVault: { } keyVault, KeyVaultClientId: var clientId })
        {
            services.AddSingleton(new SecretClient(
                keyVault, new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId))));
        }

        return services;
    }
}
