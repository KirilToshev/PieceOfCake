# Hosting on Azure

A plan, nothing has been created yet. Facts were checked against the Microsoft pages linked below on 2026-12-24.

## Goal

Run the Web API and its database on Azure at little or no cost, and try a few requests. This comes before user accounts, so **the API must only be reachable from our own IP address** until it has a login.

## Suggested setup

| Part | Service | Why |
|---|---|---|
| Database | Azure SQL Database, [free offer](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier) | 100,000 vCore-seconds and 32 GB a month per database |
| Web API | [Azure Container Apps](https://learn.microsoft.com/en-us/azure/container-apps/billing), consumption plan | Monthly free grant, scales to zero, runs the existing Dockerfile |
| `PieceOfCake.DbMigrator` | [Container Apps job](https://learn.microsoft.com/en-us/azure/container-apps/jobs), manual trigger | Runs once and exits, like in Docker Compose |
| Access | [IP restriction](https://learn.microsoft.com/en-us/azure/container-apps/ip-restrictions) on the ingress | Without rules, everyone gets in |

## Choices to make

1. **Image registry.** Container Apps accepts any public or private registry. GitHub Container Registry avoids the monthly price of Azure Container Registry, but Microsoft's pages don't name it, so try it first.
2. **Database login.**
   - SQL logins with passwords, stored as Container Apps secrets. Works with the current code. Suggested for the first try.
   - Managed identity, without passwords. Better for later. We use `Microsoft.Data.SqlClient` 7, which also needs the [`Microsoft.Data.SqlClient.Extensions.Azure`](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/azure-active-directory-authentication) package for this.
3. **Region.** Close to the users. Check that it offers the free database.

## Steps

1. Create a resource group and a budget alert.
2. Create the SQL server, then the database. **Create the database before running the migrator.** Otherwise the migrator creates one itself, and that one is billed.

   ```powershell
   az sql db create --name PieceOfCake --server <server> --resource-group <group> --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless --use-free-limit true --free-limit-exhaustion-behavior AutoPause
   ```

   Without `--use-free-limit true` the database is billed. `AutoPause` stops it at the monthly limit instead of charging. `BillOverUsage` can't be changed back.
3. Allow our own IP address and the container apps through the SQL firewall.
4. Create two database users. The migrator needs `db_ddladmin`, `db_datareader` and `db_datawriter`. The Web API only needs `db_datareader` and `db_datawriter`. Tested locally with these roles: the migrator can create everything, and the Web API can't change the schema.
5. Build and push both images from the repo root, for `linux/amd64`, with a version tag instead of `latest`:
   - `Presentation/PieceOfCake.WebApi/Dockerfile`
   - `Infrastructure/PieceOfCake.DbMigrator/Dockerfile`
6. Create the migrator job, start it, and check its log for "The database is up to date."
7. Create the Web API with external ingress on target port 8080, and add the IP rule right away.
8. Try the requests in `PieceOfCake.WebApi.http`, with `@host` set to the Azure address.

## Settings

| Setting | Web API | Migrator |
|---|---|---|
| `ConnectionStrings__SqlDatabase` | Secret, with the limited login | Secret, with the migrator login |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`, so links use the public https address | |

Never put connection strings in the repo. Don't reuse the password from `docker-compose.yml`. Leave `TrustServerCertificate` out, because Azure has a real certificate.

## Expect

- **Slow first request.** The API scales to zero, and the free database pauses after 15 minutes without use. The connection already retries (`EnableRetryOnFailure`), but check that this is long enough.
- **No OpenAPI document.** It is only served in Development.
- **Paused at the limit.** Open connections keep the database awake and use up the monthly amount.
- **HTTPS.** Azure handles HTTPS and calls the container over HTTP. Tested locally with a simulated proxy: no redirect loop, and links use the public https address.
