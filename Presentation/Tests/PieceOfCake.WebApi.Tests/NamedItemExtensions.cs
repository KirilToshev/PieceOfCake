using PieceOfCake.Client.NamedItems;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// What people do with a row in a list of things with a name.
/// </summary>
internal static class NamedItemExtensions
{
    public static string UniqueName(string start) => $"{start} {Guid.NewGuid():N}"[..20];

    public static async Task Rename(this NamedItemViewModel item, string name)
    {
        if (!item.IsChanging)
            item.ChangeCommand.Execute(null);
        item.NewName = name;
        await item.SaveCommand.ExecuteAsync(null);
    }

    public static async Task Delete(this NamedItemViewModel item)
    {
        item.Deletion.AskCommand.Execute(null);
        await item.Deletion.DeleteCommand.ExecuteAsync(null);
    }
}
