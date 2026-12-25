using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.ValueObjects;

namespace PieceOfCake.DAL.Configurations;

internal class NameConverter() : ValueConverter<Name, string>(
    name => name.Value,
    value => Name.Restore(value))
{
    public const int MaxLength = (int)Constants.FIFTY;
}
