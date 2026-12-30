using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Users;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the page where administrators choose what others may do, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppUserTests(ApiFixture api) : IAsyncLifetime
{
    private readonly ServiceProvider _app = WebAppTests.NewWebApp(api.CreateClient());

    /// <summary>
    /// Part of the addresses in this test, so the users of other tests are not in the list.
    /// </summary>
    private readonly string _part = $"{Guid.NewGuid():N}";

    public async Task InitializeAsync() =>
        Assert.Null(await WebAppTests.SignIn(_app, $"test-{ApiFixture.FirstAdmin}@example.com", "Correct-horse-1"));

    public Task DisposeAsync() => _app.DisposeAsync().AsTask();

    private async Task<UserListViewModel> OpenList()
    {
        var list = _app.GetRequiredService<UserListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        Assert.NotEmpty(list.Users);
        await Search(list, _part);
        return list;
    }

    private static async Task Search(UserListViewModel list, string text)
    {
        list.Search = text;
        await list.Searching;
        Assert.Null(list.SearchError);
    }

    private async Task<string> ReadClaims() => string.Join(",", Assert.Single((await OpenList()).Users).Claims.Where(x => x.IsGiven).Select(x => x.Name));

    [Fact]
    public async Task Administrator_Should_Find_Someone_And_Choose_What_They_May_Do()
    {
        var email = $"anna-{_part}@example.com";
        await api.RegisterAndLogin(email);
        var list = await OpenList();
        var user = Assert.Single(list.Users);
        Assert.Equal(["Can edit", "Can review"], user.Claims.Select(x => x.Label));
        Assert.DoesNotContain(user.Claims, x => x.IsGiven);

        user.Claims[0].IsGiven = true;
        await list.SaveCommand.ExecuteAsync(user);
        Assert.Equal(($"Saved for {email}.", null), (list.Status, user.Error));
        Assert.Equal("canEdit", await ReadClaims());

        // Clicking on while the first change is still being saved. What the boxes show in the end is what counts.
        user.Claims[0].IsGiven = false;
        var first = list.SaveCommand.ExecuteAsync(user);
        user.Claims[0].IsGiven = true;
        user.Claims[1].IsGiven = true;
        await Task.WhenAll(first, list.SaveCommand.ExecuteAsync(user));
        Assert.Equal(($"Saved for {email}.", null), (list.Status, user.Error));
        Assert.Equal("canEdit,canReview", await ReadClaims());

        user.Claims[0].IsGiven = user.Claims[1].IsGiven = false;
        await list.SaveCommand.ExecuteAsync(user);
        Assert.Empty(await ReadClaims());

        await Search(list, $"nobody-{_part}");
        Assert.Empty(list.Users);
        Assert.Equal(("Nobody has this in their email address.", null), (list.Hint, list.Status));
    }

    [Fact]
    public async Task Administrator_Should_Give_And_Take_Away_The_Admin_Role_After_A_Question()
    {
        var email = $"anna-{_part}@example.com";
        await api.RegisterAndLogin(email, Claims.CanEdit);
        var list = await OpenList();
        var user = Assert.Single(list.Users);

        // Nothing happens without the question, or when the answer is no.
        await list.ChangeRoleCommand.ExecuteAsync(user);
        user.AskRoleCommand.Execute(null);
        user.CancelRoleCommand.Execute(null);
        await list.ChangeRoleCommand.ExecuteAsync(user);
        Assert.False(Assert.Single((await OpenList()).Users).IsAdmin);
        Assert.Null(list.Status);

        user.AskRoleCommand.Execute(null);
        Assert.True(user.IsConfirmingRole);
        Assert.StartsWith($"Give “{email}” the admin role?", user.RoleQuestion);
        await list.ChangeRoleCommand.ExecuteAsync(user);
        Assert.Equal(($"Saved for {email}.", null), (list.Status, user.Error));
        Assert.Equal((true, false, false), (user.IsAdmin, user.IsConfirmingRole, user.IsChangingRole));
        Assert.Equal(["canManageAdmin"], user.Claims.Select(x => x.Name));
        user = Assert.Single((await OpenList()).Users);
        Assert.True(user.IsAdmin);

        // What they could do before is still there.
        user.AskRoleCommand.Execute(null);
        Assert.Equal($"Take away the admin role from “{email}”?", user.RoleQuestion);
        await list.ChangeRoleCommand.ExecuteAsync(user);
        Assert.Equal((false, null), (user.IsAdmin, user.Error));
        Assert.Equal([true, false], user.Claims.Select(x => x.IsGiven));
        Assert.False(Assert.Single((await OpenList()).Users).IsAdmin);
        Assert.Equal("canEdit", await ReadClaims());
    }

    [Fact]
    public async Task Role_And_Claims_Should_Both_Be_Saved_When_They_Change_At_Once()
    {
        await api.RegisterAndLogin($"anna-{_part}@example.com");
        var list = await OpenList();
        var user = Assert.Single(list.Users);

        user.Claims[1].IsGiven = true;
        var first = list.SaveCommand.ExecuteAsync(user);
        user.AskRoleCommand.Execute(null);
        await Task.WhenAll(first, list.ChangeRoleCommand.ExecuteAsync(user));

        Assert.Equal((true, false, null), (user.IsAdmin, user.IsConfirmingRole, user.Error));
        user = Assert.Single((await OpenList()).Users);
        Assert.True(user.IsAdmin);
        user.AskRoleCommand.Execute(null);
        await list.ChangeRoleCommand.ExecuteAsync(user);
        Assert.Equal("canReview", await ReadClaims());
    }

    [Fact]
    public async Task Administrator_Should_Let_Another_One_Manage_Administrators_Until_The_Role_Is_Gone()
    {
        await api.RegisterAndLogin($"admin-{_part}@example.com", Roles.Admin);
        var list = await OpenList();
        var user = Assert.Single(list.Users);
        Assert.Equal(("Can manage administrators", false), (Assert.Single(user.Claims).Label, user.Claims[0].IsGiven));

        user.Claims[0].IsGiven = true;
        await list.SaveCommand.ExecuteAsync(user);
        Assert.Null(user.Error);
        Assert.Equal("canManageAdmin", await ReadClaims());

        // The API takes the claim away with the role, and the page knows it.
        for (var i = 0; i < 2; i++)
        {
            user.AskRoleCommand.Execute(null);
            await list.ChangeRoleCommand.ExecuteAsync(user);
            Assert.Equal((i == 1, null), (user.IsAdmin, user.Error));
        }
        Assert.False(Assert.Single(user.Claims).IsGiven);
        Assert.Empty(await ReadClaims());
    }

    [Theory]
    [InlineData(Roles.Admin, false)]
    [InlineData(ApiFixture.FirstAdmin, true)]
    public async Task Only_Some_Administrators_Should_Take_The_Role_Away_But_Never_From_Themselves(string access, bool canManageAdmin)
    {
        await api.RegisterAndLogin($"a-{_part}@example.com", access);
        await api.RegisterAndLogin($"b-{_part}@example.com", ApiFixture.FirstAdmin);
        await api.RegisterAndLogin($"c-{_part}@example.com");
        await using var app = WebAppTests.NewWebApp(api.CreateClient());
        Assert.Null(await WebAppTests.SignIn(app, $"a-{_part}@example.com", "Correct-horse-1"));
        var list = app.GetRequiredService<UserListViewModel>();

        await Search(list, _part);

        Assert.Equal([false, canManageAdmin, true], list.Users.Select(x => x.CanChangeRole));
        Assert.Equal(["", canManageAdmin ? "canManageAdmin" : "", "canEdit,canReview"],
            list.Users.Select(x => string.Join(",", x.Claims.Select(claim => claim.Name))));
        // Who can't change it, sees it as a mark.
        Assert.Equal([canManageAdmin, !canManageAdmin, false], list.Users.Select(x => x.IsManager));

        // Every administrator can give the role, but hears first when they can't undo it.
        var user = list.Users[2];
        user.AskRoleCommand.Execute(null);
        Assert.Equal(!canManageAdmin, user.RoleQuestion.Contains("You can't take the role away again."));
        await list.ChangeRoleCommand.ExecuteAsync(user);
        Assert.Equal((true, canManageAdmin, null), (user.IsAdmin, user.CanChangeRole, user.Error));
        Assert.Equal(canManageAdmin ? ["canManageAdmin"] : [], user.Claims.Select(x => x.Name));
    }

    [Theory]
    [InlineData(ApiFixture.NoClaims, true)]
    [InlineData(Claims.CanEdit, false)]
    public async Task Change_Should_Be_Undone_When_The_Account_Is_Gone(string access, bool isGiven)
    {
        var email = $"anna-{_part}@example.com";
        await api.RegisterAndLogin(email, access);
        var list = await OpenList();
        var user = Assert.Single(list.Users);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            await userManager.DeleteAsync((await userManager.FindByEmailAsync(email))!);
        }

        user.Claims[0].IsGiven = isGiven;
        await list.SaveCommand.ExecuteAsync(user);

        Assert.Equal(!isGiven, user.Claims[0].IsGiven);
        Assert.Equal($"“{email}” no longer exists. Maybe someone deleted it.", user.Error);
        Assert.Null(list.Status);

        user.AskRoleCommand.Execute(null);
        Assert.Null(user.Error);
        await list.ChangeRoleCommand.ExecuteAsync(user);
        Assert.Equal((false, false, false), (user.IsAdmin, user.IsConfirmingRole, user.IsChangingRole));
        Assert.Equal($"“{email}” no longer exists. Maybe someone deleted it.", user.Error);
        Assert.Null(list.Status);
    }
}
