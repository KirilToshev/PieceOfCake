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
            // The migrations add the role.
            role = await context.Roles.SingleAsync(x => x.Name == Roles.Admin);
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
    public async Task Claims_Migration_Should_Keep_What_People_May_Do ()
    {
        const string before = "20261227162148_ConfirmExistingEmails";
        var reviewerRole = Guid.Parse("5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02");
        var reviewer = await AddUser("reviewer@example.com");
        var admin = await AddUser("admin@example.com");
        await using var context = NewContext();
        var adminRole = (await context.Roles.SingleAsync()).Id;

        await context.Database.MigrateAsync(before);
        context.UserRoles.AddRange(
            new IdentityUserRole<Guid> { UserId = reviewer.Id, RoleId = reviewerRole },
            new IdentityUserRole<Guid> { UserId = admin.Id, RoleId = adminRole });
        await context.SaveChangesAsync();
        await context.Database.MigrateAsync();

        Assert.Equal([(admin.Id, adminRole)], await ReadRoles());
        Assert.Equal([(reviewer.Id, Claims.CanReview, Claims.Yes)],
            (await context.UserClaims.AsNoTracking().ToListAsync()).Select(x => (x.UserId, x.ClaimType, x.ClaimValue)));
        Assert.Equal([(adminRole, Claims.CanEdit, Claims.Yes), (adminRole, Claims.CanReview, Claims.Yes)],
            (await context.RoleClaims.AsNoTracking().OrderBy(x => x.Id).ToListAsync()).Select(x => (x.RoleId, x.ClaimType, x.ClaimValue)));

        await context.Database.MigrateAsync(before);
        Assert.Equivalent(new[] { (reviewer.Id, reviewerRole), (admin.Id, adminRole) }, await ReadRoles(), strict: true);
        Assert.Empty(await context.UserClaims.AsNoTracking().ToListAsync());

        async Task<IEnumerable<(Guid User, Guid Role)>> ReadRoles () =>
            (await context.UserRoles.AsNoTracking().ToListAsync()).Select(x => (x.UserId, x.RoleId));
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
