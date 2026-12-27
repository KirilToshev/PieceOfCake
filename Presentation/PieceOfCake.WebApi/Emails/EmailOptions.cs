namespace PieceOfCake.WebApi.Emails;

/// <summary>
/// The mail server that sends our emails, from the "Email" section of the configuration.
/// </summary>
public class EmailOptions
{
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    /// <summary>
    /// Encrypts the connection. Only turn this off for the test mail server on our own computer.
    /// </summary>
    public bool UseTls { get; set; } = true;

    /// <summary>
    /// Such as "PieceOfCake &lt;noreply@example.com&gt;".
    /// </summary>
    public string? From { get; set; }

    /// <summary>
    /// The address of the Azure Key Vault with the user name and password for the mail server.
    /// The test mail server needs none.
    /// </summary>
    public Uri? KeyVault { get; set; }

    /// <summary>
    /// The client id of the Azure account that may read the Key Vault. The Web API runs as this account.
    /// </summary>
    public string? KeyVaultClientId { get; set; }
}
