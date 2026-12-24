# Data access layer

EF Core on SQL Server (planned host: Azure SQL). Implements Core's repository interfaces and `IUnitOfWork`. Depends only on Core.

- `Configurations/`: one `IEntityTypeConfiguration` per entity. Core has no EF Core attributes, so all mapping goes here.
- `Repositories/`: `GenericRepository` holds the queries; each entity's repository derives from it.
- `ServiceCollectionExtensions.AddDataAccess`: registers everything. The Web API and the tests both use it.

## Rules

- Query with a `Specification<T>` from Core, and only use expressions EF Core can translate to SQL.
- Repositories return whole aggregates. Mark a new navigation with `AutoInclude`.
- Entities create their own ids, so configure `Id` with `ValueGeneratedNever`. Otherwise EF Core treats new related entities as existing ones.
- Rebuild value objects and states from stored values with their internal `Restore` methods, which skip validation.
- `IResources` must be a singleton, because EF Core caches the model that holds it.
- Restrict deletes on the referenced side (e.g. a product used by a dish). The services check first and return a `Result`.
- SQL Server compares text ignoring case, but `Specification.IsSatisfiedBy` in memory does not.

## Tests

`Infrastructure/Tests/PieceOfCake.DAL.Tests` runs the real services against SQL Server in Docker, using Testcontainers.

- Docker must be running. The first run downloads the SQL Server image.
- Derive test classes from `DatabaseTests` and pass it the `SqlServerFixture`. All classes share one container, and each test gets its own database.
- Read data back through a new `NewUnitOfWork()`, so it comes from the database and not from the change tracker.
- Keep the image in `SqlServerFixture` the same as in `docker-compose.yml`.
