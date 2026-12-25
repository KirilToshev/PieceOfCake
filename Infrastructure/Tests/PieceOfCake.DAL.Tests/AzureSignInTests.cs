using Microsoft.Data.SqlClient;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Signing in to Azure SQL without a password needs an extra package. No code refers to it, so this notices when it goes missing.
/// </summary>
public class AzureSignInTests
{
    [Fact]
    public void Managed_Identity_Should_Be_Supported ()
    {
        var provider = SqlAuthenticationProvider.GetProvider(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity);

        Assert.NotNull(provider);
    }
}
