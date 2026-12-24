# PieceOfCake

Backend for a meal planner. Users build a library of dishes, then generate a menu: given a date range, a number of people and meal types, the app fills a calendar with what everyone eats. A dish's servings are used up before moving to the next dish, so leftovers carry into later meals.

Next steps and known issues are in `TODO.md` (repo root). Check it when picking up work, and update it when something is finished or discovered.

## Domain

- **Product**, **MeasureUnit**: together with a quantity they form an **Ingredient**.
- **MealOfTheDayType**: user-defined, e.g. breakfast, lunch.
- **Dish**: ingredients, serving size, suitable meal types. States: Draft -> AwaitingApproval -> Active or Rejected. Editing returns it to Draft.
- **Menu**: period, people, meal types and the generated calendar. The algorithm is an `IMenuCalculationStrategy`, chosen by `MenuType`.

## Architecture: Clean Architecture

Dependencies point inwards, towards Core.

- `Core/PieceOfCake.Core`: entities, value objects, business rules, repository interfaces. No EF Core or ASP.NET.
- `Core/PieceOfCake.Application`: use-case services, DTOs, mapping. Depends only on Core.
- `Infrastructure/PieceOfCake.DAL`: data access. Read `Infrastructure/PieceOfCake.DAL/CLAUDE.md` before changing it or its tests.
- `Infrastructure/PieceOfCake.DbMigrator`: console app that applies the migrations and starting data. Runs before the Web API.
- `Presentation/PieceOfCake.WebApi`: thin controllers and dependency injection setup. No business logic.
- `Infrastructure/Tests/PieceOfCake.DAL.Tests`: integration tests for the DAL. They need Docker.
- `Core/Tests/Unit Tests`: `PieceOfCake.Core.Tests`, `PieceOfCake.Application.Tests` and the shared `PieceOfCake.Tests.Common`.

Folders on disk mirror the solution folders in `PieceOfCake.sln`. Keep them in step.

Code is grouped by feature within Core and Application (`DishFeature`, `IngredientFeature`, `MenuFeature`).

## Result pattern

- Use `Result` / `Result<T>` from `CSharpFunctionalExtensions` for expected failures: validation, not found, broken business rules.
- Keep exceptions for bugs and infrastructure failures.
- Create and change entities through methods that return a `Result` (`Create`, `Update`), never public constructors or setters.
- Chain with `Bind`, `Map` and `Tap`, or return early on `IsFailure`.
- Controllers translate a `Result` into an HTTP response.

## Conventions

- User-facing error text goes through `IResources`. Add new messages to both the default and `bg-BG` `.resx` files.
- Services return DTOs, not entities.
- Repository queries take a `Specification<T>`, kept in the feature's `Specifications` folder in Core. Combine them with `And` / `Or`. Use `AnyAsync` for existence checks.
- Pass a `CancellationToken` through async calls, and await them.
- Tests use xUnit and NSubstitute. Shared fakes are in `Tests.Common`.
