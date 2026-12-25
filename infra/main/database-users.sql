-- Gives the migrator and the Web API their accounts in the database.
-- Run it by hand in SSMS, once per database, after the pipeline has created the identities.
-- Running it again changes nothing.

SET XACT_ABORT ON;

IF DB_NAME() <> N'PieceOfCake'
    THROW 50000, N'Wrong database. Select PieceOfCake in the toolbar and run this again.', 1;

-- The migrator creates the tables and fills in the starting data.
IF USER_ID(N'id-pieceofcake-migrator') IS NULL
    CREATE USER [id-pieceofcake-migrator] FROM EXTERNAL PROVIDER;

ALTER ROLE db_ddladmin ADD MEMBER [id-pieceofcake-migrator];
ALTER ROLE db_datareader ADD MEMBER [id-pieceofcake-migrator];
ALTER ROLE db_datawriter ADD MEMBER [id-pieceofcake-migrator];

-- The Web API only reads and writes data. It can't change the tables.
IF USER_ID(N'id-pieceofcake-webapi') IS NULL
    CREATE USER [id-pieceofcake-webapi] FROM EXTERNAL PROVIDER;

ALTER ROLE db_datareader ADD MEMBER [id-pieceofcake-webapi];
ALTER ROLE db_datawriter ADD MEMBER [id-pieceofcake-webapi];

-- Shows the result.
SELECT u.name AS [user], r.name AS [role]
FROM sys.database_role_members AS m
JOIN sys.database_principals AS u ON u.principal_id = m.member_principal_id
JOIN sys.database_principals AS r ON r.principal_id = m.role_principal_id
WHERE u.name LIKE N'id-pieceofcake-%'
ORDER BY u.name, r.name;
