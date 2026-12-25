namespace PieceOfCake.Core.Common;

public static class Extensions
{
    public static bool HasDuplicates<T>(this IEnumerable<T> values)
    {
        return values.Distinct().Count() != values.Count();
    }
}
