using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.DAL;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class UsersTests(ApiFixture api)
{
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    private async Task<UserListGetDto> Find (string text) =>
        (await _admin.GetFromJsonAsync<UserListGetDto>($"/api/users?text={Uri.EscapeDataString(text)}"))!;

    [Fact]
    public async Task Users_Should_Come_With_What_They_May_Do ()
    {
        // Part of each address, so the users of other tests are not in the answer.
        var part = $"{Guid.NewGuid():N}";
        await api.RegisterAndLogin($"a-{part}@example.com");
        await api.RegisterAndLogin($"b-{part}@example.com");
        await api.RegisterAndLogin($"c-{part}@example.com", Claims.CanReview);
        await api.RegisterAndLogin($"d-{part}@example.com", Roles.Admin);

        // Capitals and spaces around the text don't matter.
        var found = await Find($" {part.ToUpperInvariant()} ");

        Assert.False(found.HasMore);
        Assert.Equal(
            [("c", false, "canReview"), ("d", true, ""), ("a", false, ""), ("b", false, "")],
            found.Users.Select(x => (x.Email[..1], x.IsAdmin, string.Join(",", x.Claims))));
        Assert.Contains((await _admin.GetFromJsonAsync<UserListGetDto>("/api/users"))!.Users, x => x.IsAdmin);
        // In SQL these two mean "any text".
        Assert.Empty((await Find($"%{part}")).Users);
        Assert.Empty((await Find($"_{part}")).Users);
    }

    [Fact]
    public async Task Long_List_Should_Say_That_There_Are_More ()
    {
        var part = $"{Guid.NewGuid():N}";
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PocDbContext>();
            context.Users.AddRange(Enumerable.Range(10, 51).Select(x => $"{x}-{part}@example.com")
                .Select(email => new User { UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email }));
            await context.SaveChangesAsync();
        }

        var found = await Find(part);
        Assert.Equal((50, true), (found.Users.Count, found.HasMore));

        found = await Find($"0-{part}");
        Assert.Equal((6, false), (found.Users.Count, found.HasMore));
    }
}
