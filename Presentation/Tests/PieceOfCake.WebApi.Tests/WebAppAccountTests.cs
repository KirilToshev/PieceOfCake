using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Accounts;
using PieceOfCake.DAL.Identity;
using PieceOfCake.Web.Accounts;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the page of your own account, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppAccountTests(ApiFixture api)
{
    private const string Password = "Correct-horse-1";
    private const string OtherPassword = "Another-password-2";

    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    private async Task<ServiceProvider> NewSignedInApp(HttpClient http)
    {
        var app = WebAppTests.NewWebApp(http);
        Assert.Null(await WebAppTests.SignIn(app, _email, Password));
        return app;
    }

    [Fact]
    public async Task User_Should_Change_The_Password_And_Only_Stay_Signed_In_Here()
    {
        await api.RegisterAndLogin(_email);
        // Checks at every request whether a login still counts, and not every 30 minutes.
        await using var strictApi = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero)));
        await using var app = await NewSignedInApp(strictApi.CreateClient());
        await using var otherDevice = await NewSignedInApp(strictApi.CreateClient());
        var form = app.GetRequiredService<ChangePasswordViewModel>();
        Assert.Equal(_email, form.Email);

        foreach (var (current, chosen, error) in new[]
        {
            ("Wrong-password-1", OtherPassword, "The current password is wrong."), (Password, "short", "at least 6 characters")
        })
        {
            (form.CurrentPassword, form.NewPassword) = (current, chosen);
            await form.SaveCommand.ExecuteAsync(null);
            Assert.Contains(error, form.Error);
            Assert.Null(form.Status);
        }

        (form.CurrentPassword, form.NewPassword) = (Password, OtherPassword);
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal((null, "", ""), (form.Error, form.CurrentPassword, form.NewPassword));
        Assert.StartsWith("Your password is changed.", form.Status);

        Assert.True((await app.GetRequiredService<Session>().LoadAsync()).IsSuccess);
        Assert.True((await otherDevice.GetRequiredService<Session>().LoadAsync()).IsFailure);
        Assert.Contains("is wrong", await WebAppTests.SignIn(otherDevice, _email, Password));
        Assert.Null(await WebAppTests.SignIn(otherDevice, _email, OtherPassword));
    }

    [Fact]
    public async Task User_Should_Change_And_Remove_The_Display_Name()
    {
        await api.RegisterAndLogin(_email);
        await using var app = await NewSignedInApp(api.CreateClient());
        var session = app.GetRequiredService<Session>();
        // What the page header shows.
        var header = new SessionAuthenticationStateProvider(session);
        async Task<string?> ReadHeader() => (await header.GetAuthenticationStateAsync()).User.Identity!.Name;
        var form = app.GetRequiredService<DisplayNameViewModel>();
        Assert.Equal(("", _email), (form.DisplayName, await ReadHeader()));

        form.DisplayName = "boss@example.com";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.StartsWith("A name can't contain @", form.Error);
        Assert.Equal((null, _email), (form.Status, await ReadHeader()));

        form.DisplayName = " Anna ";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal((null, "Your name is saved.", "Anna"), (form.Error, form.Status, form.DisplayName));
        Assert.Equal("Anna", await ReadHeader());
        await session.LoadAsync();
        Assert.Equal("Anna", await ReadHeader());
        Assert.Equal("Anna", app.GetRequiredService<DisplayNameViewModel>().DisplayName);

        form.DisplayName = " ";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal((null, "Your name is removed. Others see your email address again."), (form.Error, form.Status));
        await session.LoadAsync();
        Assert.Equal((null, _email), (session.User!.DisplayName, await ReadHeader()));
    }

    [Fact]
    public async Task User_Should_Delete_The_Account_In_Two_Steps_With_The_Password()
    {
        await api.RegisterAndLogin(_email);
        await using var app = await NewSignedInApp(api.CreateClient());
        var session = app.GetRequiredService<Session>();
        var form = app.GetRequiredService<DeleteAccountViewModel>();
        Assert.True(form.CanDelete);

        // Nothing happens without the first step, also when the browser filled in the password.
        form.Password = Password;
        await form.DeleteCommand.ExecuteAsync(null);
        Assert.True((await session.LoadAsync()).IsSuccess);

        form.AskCommand.Execute(null);
        Assert.Equal((true, ""), (form.IsConfirming, form.Password));
        form.Password = "Wrong-password-1";
        await form.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(("The current password is wrong.", false, true), (form.Error, form.IsDeleted, form.IsConfirming));
        Assert.NotNull(session.User);

        form.CancelCommand.Execute(null);
        Assert.Equal((null, false), (form.Error, form.IsConfirming));

        form.AskCommand.Execute(null);
        form.Password = Password;
        await form.DeleteCommand.ExecuteAsync(null);
        Assert.Equal((null, true), (form.Error, form.IsDeleted));
        Assert.Null(session.User);
        Assert.Contains("is wrong", await WebAppTests.SignIn(app, _email, Password));
    }

    [Fact]
    public async Task Administrators_Should_Keep_Their_Account()
    {
        await api.RegisterAndLogin(_email, Roles.Admin);
        await using var app = await NewSignedInApp(api.CreateClient());

        Assert.False(app.GetRequiredService<DeleteAccountViewModel>().CanDelete);
    }
}
