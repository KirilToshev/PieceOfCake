namespace PieceOfCake.Contracts.Common;

/// <summary>
/// The languages of the apps, the error messages and the emails.
/// </summary>
public static class Languages
{
    public const string English = "en";
    public const string Bulgarian = "bg";

    public static readonly IReadOnlyList<string> All = [English, Bulgarian];
}
