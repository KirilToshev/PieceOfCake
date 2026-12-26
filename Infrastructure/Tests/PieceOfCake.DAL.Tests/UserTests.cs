using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.DAL.Tests;

public class UserTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static User NewUser (string email) =>
        new() { UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email };

    [Fact]
    public async Task User_Should_Be_Read_Back_With_Role ()
    {
        var user = NewUser("anna@example.com");
        IdentityRole<Guid> role;
        await using (var context = NewContext())
        {
            // The migrations add the roles.
            role = await context.Roles.SingleAsync(x => x.Name == Roles.Reviewer);
            context.Add(user);
            context.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
            await context.SaveChangesAsync();
        }

        await using var newContext = NewContext();
        var stored = await newContext.Users.SingleAsync(x => x.Id == user.Id);
        var link = await newContext.UserRoles.SingleAsync();

        Assert.NotEqual(Guid.Empty, stored.Id);
        Assert.Equal("anna@example.com", stored.Email);
        Assert.Equal((stored.Id, role.Id), (link.UserId, link.RoleId));
    }

    [Fact]
    public async Task Database_Should_Reject_Second_Account_With_The_Same_Name ()
    {
        await using var context = NewContext();
        context.AddRange(NewUser("anna@example.com"), NewUser("Anna@example.com"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Login_Key_Should_Be_Read_Back ()
    {
        await using (var context = NewContext())
        {
            context.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = "key-1", Xml = "<key />" });
            await context.SaveChangesAsync();
        }

        await using var newContext = NewContext();

        Assert.Equal("<key />", (await newContext.DataProtectionKeys.SingleAsync()).Xml);
    }
}
