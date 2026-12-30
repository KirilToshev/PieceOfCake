using System.Globalization;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// Dates as text, in the language of the user.
/// </summary>
internal static class MenuDates
{
    private const string Format = "d MMM yyyy";

    private static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static string Period(DateOnly start, DateOnly end) =>
        start == end ? start.ToString(Format, Culture) : $"{start.ToString(Format, Culture)} – {end.ToString(Format, Culture)}";

    /// <summary>
    /// Without the year, because the menu already shows it.
    /// </summary>
    public static string Day(DateOnly date) => date.ToString("dddd, d MMMM", Culture);

    /// <summary>
    /// For the start of a title, because not every language writes the name of a day with a capital.
    /// </summary>
    public static string WithCapital(string text) => char.ToUpper(text[0], Culture) + text[1..];
}
