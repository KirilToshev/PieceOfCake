-- Makes someone the first administrator: they get the role, and the claim canManageAdmin.
-- Every administrator can give the role to others in the app. Only with that claim, they can also take it away,
-- and give and take away the claim itself.
-- 1. Register in the app with your email address, and confirm it with the code from the email.
-- 2. Fill in that address below and run this by hand in SSMS. Don't save it here: this file is public.
-- 3. Sign in to the app again.
-- Running it again changes nothing.

SET XACT_ABORT ON;

DECLARE @email nvarchar(256) = N'';

IF DB_NAME() <> N'PieceOfCake'
    THROW 50000, N'Wrong database. Select PieceOfCake in the toolbar and run this again.', 1;

DECLARE @userId uniqueidentifier = (SELECT Id FROM AspNetUsers WHERE NormalizedUserName = UPPER(@email));
DECLARE @roleId uniqueidentifier = (SELECT Id FROM AspNetRoles WHERE NormalizedName = N'ADMIN');

IF @userId IS NULL
    THROW 50000, N'There is no account with this email address. Register in the app first.', 1;
IF @roleId IS NULL
    THROW 50000, N'The admin role is missing. Run the migrator first.', 1;
IF NOT EXISTS (SELECT 1 FROM AspNetRoleClaims WHERE RoleId = @roleId)
    THROW 50000, N'The admin role has no claims yet, so it could not change anything. Run the migrator first.', 1;

INSERT INTO AspNetUserRoles (UserId, RoleId)
SELECT @userId, @roleId
WHERE NOT EXISTS (SELECT 1 FROM AspNetUserRoles WHERE UserId = @userId AND RoleId = @roleId);

INSERT INTO AspNetUserClaims (UserId, ClaimType, ClaimValue)
SELECT @userId, N'canManageAdmin', N'true'
WHERE NOT EXISTS (SELECT 1 FROM AspNetUserClaims WHERE UserId = @userId AND ClaimType = N'canManageAdmin' AND ClaimValue = N'true');

-- Shows all administrators, and which of them can manage the others.
SELECT u.Email AS [administrator],
    CASE WHEN EXISTS (SELECT 1 FROM AspNetUserClaims AS uc WHERE uc.UserId = u.Id AND uc.ClaimType = N'canManageAdmin' AND uc.ClaimValue = N'true')
        THEN N'yes' ELSE N'no' END AS [canManageAdmin]
FROM AspNetUserRoles AS ur
JOIN AspNetUsers AS u ON u.Id = ur.UserId
WHERE ur.RoleId = @roleId
ORDER BY u.Email;
