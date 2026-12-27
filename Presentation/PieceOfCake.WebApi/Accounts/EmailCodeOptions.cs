namespace PieceOfCake.WebApi.Accounts;

public class EmailCodeOptions
{
    /// <summary>
    /// How long a code from an email works.
    /// </summary>
    public TimeSpan Lifespan { get; set; } = TimeSpan.FromMinutes(15);
}
