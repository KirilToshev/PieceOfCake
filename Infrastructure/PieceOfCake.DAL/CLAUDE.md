# Data access layer

EF Core on SQL Server (planned host: Azure SQL). Implements Core's repository interfaces and `IUnitOfWork`. Depends only on Core.

- `Configurations/`: one `IEntityTypeConfiguration` per entity. Core has no EF Core attributes, so all mapping goes here.
- `Repositories/`: `GenericRepository` holds the queries; each entity's repository derives from it. Those with long lists derive from `NamedRepository`, which loads them page by page.
- `Identity/`: the `User` account of ASP.NET Core Identity. Its tables start with `AspNet`. Entities in Core only store the id of a user.
- `ServiceCollectionExtensions.AddDataAccess`: registers everything. The Web API and the tests both use it.

## Rules

- Query with a `Specification<T>` from Core, and only use expressions EF Core can translate to SQL.
- Repositories return whole aggregates. Mark a new navigation with `AutoInclude`. The only exception is `DishPicture.Content`, which is too big: read it with `GetContentAsync`.
- Entities create their own ids, so configure `Id` with `ValueGeneratedNever`. Otherwise EF Core treats new related entities as existing ones.
- Rebuild value objects and states from stored values with their internal `Restore` methods, which skip validation.
- `IResources` must be a singleton, because EF Core caches the model that holds it.
- Restrict deletes on the referenced side (e.g. a product used by a dish). The services check first and return a `Result`.
- A page starts after the position of the last item (`PagePosition`: rank, name and id), not at a number, so changes to other items never skip or repeat one. Sort and compare it only in SQL, because .NET sorts names in another order.
- SQL Server compares text ignoring case, but `Specification.IsSatisfiedBy` in memory does not.

## Migrations and seeding

- Migrations live in `Migrations/`. Add one after every model change, and read it before committing:
  `dotnet tool restore`, then `dotnet ef migrations add <Name>`. The project options come from `.config/dotnet-ef.json`.
- `Infrastructure/PieceOfCake.DbMigrator` applies them, seeds and exits. Docker Compose runs it before the Web API, which never migrates the database itself.
- For a local database, run that project or `dotnet ef database update`. The EF Core tools also start from it. The only local database is the one in Docker (`docker compose up -d pieceofcake.database`). Its connection string is the `ConnectionStrings:SqlDatabase` user secret of the migrator and the Web API, and is not in `appsettings.json`.
- Docker Compose keeps the database in the `database-data` volume. `docker compose down -v` deletes it for a fresh start.
- Never edit a migration that has been applied to a shared database. Add a new one.
- `IdentityOptions.Stores` in `AddDataAccess` decides what the user tables look like. Set it only there, because the migrator and the Web API need the same values. Changing it needs a migration.
- `DatabaseSeeder` adds starting data through `UseSeeding` / `UseAsyncSeeding`, after every migration run. It only fills a database that has no data yet, because users own that data afterwards.
- Seeded names also exist in the test databases, so tests must use other names.

## Tests

`Infrastructure/Tests/PieceOfCake.DAL.Tests` runs the real services against SQL Server in Docker, using Testcontainers.

- Docker must be running. The first run downloads the SQL Server image.
- Derive test classes from `DatabaseTests` and pass it the `SqlServerFixture`. All classes share one container, and each test gets its own database.
- Read data back through a new `NewUnitOfWork()`, so it comes from the database and not from the change tracker.
- Keep the image in `SqlServerFixture` and the Web API tests' `ApiFixture` the same as in `docker-compose.yml`.
