-- Makes someone an administrator. Only needed for the first one: after that, administrators do it in the app.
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

-- Shows all administrators.
SELECT u.Email AS [administrator]
FROM AspNetUserRoles AS ur
JOIN AspNetUsers AS u ON u.Id = ur.UserId
WHERE ur.RoleId = @roleId
ORDER BY u.Email;
