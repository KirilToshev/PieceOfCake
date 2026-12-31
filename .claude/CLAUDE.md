# PieceOfCake

Backend for a meal planner. Users share a library of dishes, each generating their own menus from it: given a date range, a number of people and meal types, the app fills a calendar with what everyone eats. A dish's servings are used up before moving to the next dish, so leftovers carry into later meals.

Next steps and known issues are in `TODO.md` (repo root). Check it when picking up work, and update it when something is finished or discovered.
The Azure hosting plan is in `docs/azure.md`. Read it before working on hosting or CI/CD.
What users and roles can do is in `docs/users.md`. Read it before working on accounts, permissions or dish approval.

## Domain

- **Product**, **MeasureUnit**: together with a quantity they form an **Ingredient**. A product is private or public, like a dish, and a public dish only has public products.
- **MealOfTheDayType**: user-defined, e.g. breakfast, lunch.
- **Dish**: ingredients, serving size, suitable meal types. States: Draft -> AwaitingApproval -> Active or Rejected. Another recipe or a new picture returns it to Draft, except when someone we trust edits a public or waiting dish.
- **DishPicture**: up to 5 per dish, stored in the database. It is uploaded first, and gets to a dish when that is saved.
- **Menu**: period, people, meal types and the generated calendar. The algorithm is an `IMenuCalculationStrategy`, chosen by `MenuType`.

The app is a shared library with user accounts, which is why dishes need approval. Every endpoint needs a signed-in user, unless it has `[AllowAnonymous]`. The API is open to the internet, so an endpoint with `[AllowAnonymous]` also needs a rate limit, see `docs/users.md`.

## Run it locally

Needs Docker, and the `ConnectionStrings:SqlDatabase` user secret in the Web API and the migrator.

- `docker compose up -d --wait pieceofcake.database pieceofcake.mail`. The second one catches all emails: read them at http://localhost:8025
- `dotnet run --project Infrastructure/PieceOfCake.DbMigrator`
- `dotnet run --project Presentation/PieceOfCake.WebApi --launch-profile http`, then open http://localhost:5283 for the web app, `/swagger`, or use `PieceOfCake.WebApi.http`
- Everything in containers: `docker compose up --build`
- Tests: `dotnet test PieceOfCake.sln`

Before consider opening a new pull request give the instructions to start the local project and connect to local database. Include migration step only if needed.

## Architecture: Clean Architecture

Dependencies point inwards, towards Core.

- `Core/PieceOfCake.Core`: entities, value objects, business rules, repository interfaces. No EF Core or ASP.NET.
- `Core/PieceOfCake.Contracts`: the DTOs, which the Web API and the apps send each other. Depends on nothing, because the web and mobile apps include it.
- `Core/PieceOfCake.Application`: use-case services, and mapping to the DTOs. Depends only on Core and Contracts.
- `Infrastructure/PieceOfCake.DAL`: data access. Read `Infrastructure/PieceOfCake.DAL/CLAUDE.md` before changing it or its tests.
- `Infrastructure/PieceOfCake.DbMigrator`: console app that applies the migrations and starting data. Runs before the Web API.
- `Presentation/PieceOfCake.WebApi`: thin controllers, accounts, emails and dependency injection setup. No business logic. Also serves the web app, see `WebApp/`.
- `Presentation/PieceOfCake.Client`: what the web app and the coming mobile app, for Android and iOS, share: calling the API, signing in, the logic behind each page (`...ViewModel`), and the texts. No Blazor or MAUI, and it depends only on Contracts.
- `Presentation/PieceOfCake.Web`: the web app, in Blazor WebAssembly. It runs in the browser and only draws the pages. Read "Web app" below before changing it.
- `Infrastructure/Tests/PieceOfCake.DAL.Tests`: integration tests for the DAL. They need Docker.
- `Presentation/Tests/PieceOfCake.WebApi.Tests`: sends HTTP requests to the whole app. They need Docker.
- `Core/Tests/Unit Tests`: `PieceOfCake.Core.Tests`, `PieceOfCake.Application.Tests` and the shared `PieceOfCake.Tests.Common`.

Folders on disk mirror the solution folders in `PieceOfCake.sln`. Keep them in step.

Code is grouped by feature within Core, Contracts and Application (`DishFeature`, `IngredientFeature`, `MenuFeature`).

## Branches and CI/CD

CI/CD, Terraform and Azure are also a learning project. Explain each concept first, make one small change at a time, and let the user run it before moving on. Don't generate the whole setup at once.

- `develop`: commit all work here.
- `main`: the released version. Never commit or push to it. It only changes through a pull request from `develop`, and merging one triggers CD, so treat every merge as a release.
- Merge `develop` into `main` with a merge commit, not squash or rebase, and keep `develop` afterwards. Otherwise the two histories drift apart and later pull requests conflict.
- **CI** (`.github/workflows/ci.yml`): builds and runs all tests, builds both Docker images and checks the Terraform files, on every pull request and every push to `develop`. If `develop` turns red, fix it before adding more work.
- **Plan** (`.github/workflows/plan.yml`): on every pull request, shows what merging would change in Azure. It signs in with an identity that can only read.
- **CD** (`.github/workflows/deploy.yml`): on every merge to `main`, builds the Web API and migrator images and pushes them to GitHub Container Registry, tagged with the commit id. After an approval it applies `infra/main`, runs the migrator and then updates the Web API, see `docs/azure.md`.
- A GitHub ruleset protects `main`: pull requests only, all four checks must pass, no force pushes or deletion. It is defined in `infra/bootstrap/ruleset.tf`, so change it there and apply `bootstrap` by hand.
- The checks are the `name`s of the jobs in `ci.yml` and `plan.yml`: `Build and test`, `Build images`, `Check Terraform` and `Plan Azure changes`. Renaming one blocks every merge until the ruleset is updated too.
- The repo and its workflow logs are public. Never commit or print secrets.

## Infrastructure as code

The plan and what we learned are in `docs/azure.md`.

- Terraform in `infra/` defines all Azure resources, GitHub settings and the DNS records of our domain `piece-of-cake.app`. GitHub Actions workflows in `.github/workflows/` define the CI/CD pipelines.
- Don't create or change resources in the Azure portal, the Cloudflare dashboard or with `az`. Change the code and let the pipeline apply it. The only exception is `infra/bootstrap`, which is applied by hand once.
- Never put secrets in Terraform files or variables, because they end up in its state.

## Result pattern

- Use `Result` / `Result<T>` from `CSharpFunctionalExtensions` for expected failures: validation, not found, broken business rules.
- Keep exceptions for bugs and infrastructure failures.
- Create and change entities through methods that return a `Result` (`Create`, `Update`), never public constructors or setters.
- Chain with `Bind`, `Map` and `Tap`, or return early on `IsFailure`.
- Controllers translate a `Result` into an HTTP response. `CrudController` has the shared endpoints and this translation: 404 for a missing item, 409 for one still in use, 400 for other failures.

## Web app

- A `.razor` file only draws and passes on clicks. What it shows and does goes in a view model in `PieceOfCake.Client`, so the mobile app can use it too.
- View models use `CommunityToolkit.Mvvm`: `[ObservableProperty]` for values and `[RelayCommand]` for actions. They get data through `ApiClient`, which returns a `Result` with a text for the user.
- Every page needs a signed-in user, unless it has `[AllowAnonymous]`. That only decides what people see. The API does the real check.
- Texts go in `AppTexts.resx` and `AppTexts.bg.resx`. The server picks the language: the one the user chose with the flags at the top, or else the one of the browser. A new choice loads the page again, because a running app can't change its language.
- The pages and files must load without the database, because the free one sleeps. So the login cookie is only sent to `/api`.
- Blazor removes unused code when it is published. After adding a package, also try the web app from the Docker image.
- Testing the web app using a browser only when specificaly asked for in the prompt. Oterwise skip the browser clicking tests and let the developer test them localy.

## Conventions

- User-facing error text goes through `IResources`. Add new messages to both the default and `bg` `.resx` files.
- Services return DTOs, not entities.
- Repository queries take a `Specification<T>`, kept in the feature's `Specifications` folder in Core. Combine them with `And` / `Or`. Use `AnyAsync` for existence checks.
- Pass a `CancellationToken` through async calls, and await them.
- Tests use xUnit and NSubstitute. Shared fakes are in `Tests.Common`.
- Fix error like this one: "IDE0005: Using directive is unnecessary."
