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
        Assert.Null(await WebAppTests.SignIn(_app, $"test-{Roles.Admin}@example.com", "Correct-horse-1"));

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
    public async Task Administrators_Should_Have_Nothing_To_Choose()
    {
        await api.RegisterAndLogin($"admin-{_part}@example.com", Roles.Admin);

        var user = Assert.Single((await OpenList()).Users);

        Assert.True(user.IsAdmin);
        Assert.Empty(user.Claims);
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
    }
}
