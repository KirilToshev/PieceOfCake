# TODO

Work through the first three sections in order.

**Decided:** PieceOfCake is a shared library with user accounts, not an app for one household. So dishes keep their approval step.

## 1. Host on Azure and try it out

Everything is infrastructure as code, in this repo: Terraform for Azure and the GitHub settings, GitHub Actions for the CI/CD pipelines. The plan, known difficulties and open choices are in [docs/azure.md](docs/azure.md).

- [x] Install the Azure CLI and Terraform, and sign in with `az login`
- [x] Agree on the open choices in the plan: database login, region, and approval before deploying
- [x] Add the Terraform files that must stay private to `.gitignore`
- [x] `ci.yml`: build and run all tests on every pull request. Needs nothing from Azure, so it can come first
- [x] Protect `main` on GitHub: changes only through pull requests with a green `Build and test`
- [x] `deploy.yml`: build both images and push them to GitHub Container Registry
- [x] Learn the Terraform basics: create one harmless Azure resource from our own computer, then delete it
- [x] Move the `main` ruleset into Terraform with the other GitHub settings, and require `Build images` and `Check Terraform` too
- [x] Build both images in `ci.yml` too, so a broken Dockerfile is found before merging to `main`
- [x] `infra/bootstrap`: state storage, budget alert, the identity GitHub signs in with, and the `production` environment. Run once by hand
- [x] `infra/main`: free database, Container Apps environment, Web API and migrator job
- [x] Add the Terraform checks that don't need Azure to `ci.yml`: formatting and `validate`
- [x] Run `terraform plan` on pull requests, with its own read-only identity
- [x] Create the database users for the migrator and the Web API: run `infra/main/database-users.sql` in SSMS
- [x] `deploy.yml`: apply Terraform, run the migrator, then update the Web API
- [x] Check that the API is open only to our own IP address, because it has no login yet. Every deployment checks this
- [ ] Try a few requests from `PieceOfCake.WebApi.http`: list dishes, create a menu, fill its calendar, delete it. Only deleting is left
- [x] Add a `/health` endpoint, and API documentation at `/swagger`
- [ ] Let Azure call `/health`: add probes to `infra/main/web-api.tf`. **This is the next step**, but only after `/health` is released. CD applies Terraform before it updates the image, so the old version would be asked for a page it doesn't have

## 2. Authentication and authorization with claims

Agree on these first:

- [ ] Where accounts live: ASP.NET Core Identity in our own database, or an external provider such as Microsoft Entra External ID
- [ ] Which claims exist and who gets them, e.g. `dishes.approve`, and how the first administrator is created
- [ ] Who may change products, measure units and meal types, since everyone shares them
- [ ] Whether menus are private to their user (suggested: yes)

Then:

- [ ] Require a signed-in user for every endpoint by default
- [ ] Add a policy per claim, and use the policies in the controllers
- [ ] Store the owner of a dish and of a menu (new migration). The seeded dishes have no owner
- [ ] Only let owners change their dishes and menus
- [ ] Test each endpoint without a login, without the claim, and with it
- [ ] Remove the IP restriction on Azure, in Terraform. Decide first whether `/swagger` stays open to everyone

## 3. Dish approval

- [ ] Endpoints to submit, approve and reject a dish, with a rejection reason. `Dish` already has the transitions (`SubmitForApproval`, `Appove`, `Reject`), but the API can't reach them, so new dishes stay in Draft
- [ ] Only approved (Active) dishes in menus: `Menu.GenerateCalendar` ignores the state now
- [ ] Decide what others see of dishes that aren't approved, and what happens to menus when a dish in them is edited, which returns it to Draft

## Later

- [ ] Menu summary and shopping list
- [ ] Diet-based menus: high-protein, vegetarian, low-carb
- [ ] Link the people in a menu to user accounts, instead of only a number
- [ ] Cache the lookups in `DishService`

## Done

- [x] EF Core mappings, repositories and `IUnitOfWork`, with the Specification pattern
- [x] DAL tests against SQL Server in Docker
- [x] First migration, starting data, and `PieceOfCake.DbMigrator` to apply them
- [x] Application services, and controllers for all features, with tests over HTTP
- [x] Menus are limited to 31 days and 20 people, and refuse unknown meal types
