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

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>
    /// Such as "PieceOfCake &lt;noreply@example.com&gt;".
    /// </summary>
    public string? From { get; set; }
}
