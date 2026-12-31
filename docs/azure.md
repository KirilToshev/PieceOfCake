# Hosting on Azure

The plan, and what we learned building it. `infra/bootstrap` and `infra/main` exist, and every deployment applies `infra/main`, runs the migrator and then updates the Web API, after an approval. Facts were checked against the linked pages on 2026-12-24.

## Goal

Run the Web API and its database on Azure at little or no cost. Everyone can reach the API, but without an account only registering, signing in, `/swagger` and `/health` work.

**Everything is defined as code in this repo.** Terraform describes the Azure resources and the GitHub settings. GitHub Actions workflows describe the CI/CD pipelines and run Terraform. Nothing is created or changed by hand in the Azure portal, except the first setup below.

## Resources

| Part | Service | Why |
|---|---|---|
| Database | Azure SQL Database, [free offer](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier) | 100,000 vCore-seconds and 32 GB a month per database |
| Web API | [Azure Container Apps](https://learn.microsoft.com/en-us/azure/container-apps/billing), consumption plan | Monthly free grant, scales to zero, runs the existing Dockerfile |
| `PieceOfCake.DbMigrator` | [Container Apps job](https://learn.microsoft.com/en-us/azure/container-apps/jobs), manual trigger | Runs once and exits, like in Docker Compose |
| Access | Open to everyone | Endpoints need a login, and [limits](users.md) stop guessing. To close it again, add an [IP restriction](https://learn.microsoft.com/en-us/azure/container-apps/ip-restrictions) to the ingress in `infra/main/web-api.tf` |
| Images | GitHub Container Registry | No monthly price, unlike Azure's. Container Apps accepts any registry, but Microsoft's pages don't name this one, so try it first |
| Terraform state | [Azure Storage](https://developer.hashicorp.com/terraform/language/backend/azurerm) | Shared by the pipeline and our computers, with locking |

## Files

```
infra/
  bootstrap/    run once from our own computer
  main/         the resources above, applied by the pipeline
.github/workflows/
  ci.yml        every pull request, and every push to develop
  plan.yml      every pull request
  deploy.yml    every push to main
```

- **`bootstrap`** creates what the pipeline itself needs: the storage for the state, the app's empty resource group, the Azure identity GitHub signs in with, and the GitHub environment and variables. The identity can only change that resource group and the state of `main`. So `bootstrap` also switches on the Azure services `main` uses, and holds the Key Vault and the budget alert for the whole subscription. It can't run in the pipeline, because the pipeline depends on it.
- **`main`** creates the database, Container Apps environment, Web API and migrator job, and the DNS records of our domain.

## Pipelines

**`ci.yml`**: build, run all tests (they need Docker, which GitHub's Linux runners have), build both images, `terraform fmt -check` and `terraform validate`.

**`plan.yml`**: `terraform plan` for `infra/main`, to show what merging would change in Azure.

**`deploy.yml`**, in this order:

1. Run the same checks. Not there yet, and maybe not needed, because `main` only accepts pull requests with green checks.
2. Build both images and push them, tagged with the commit id instead of `latest`. **Done.**
3. `terraform apply`.
4. Set the new image on the migrator job, start it, and wait for it to succeed.
5. Only then set the new image on the Web API, wait until Azure says it is ready, and check that a request without a login gets a 401.

Terraform would update the job and the API together, and doesn't run the job. So it creates both, but ignores later image changes (`ignore_changes`), and the pipeline does steps 4 and 5.

## Rules

- **No stored Azure password in GitHub.** The workflows sign in with [OpenID Connect](https://learn.microsoft.com/en-us/azure/developer/github/connect-from-azure-openid-connect).
- **No secrets in Terraform.** Terraform [saves secret values in its state](https://developer.hashicorp.com/terraform/language/manage-sensitive-data), even when marked `sensitive`. This is the main reason to log in to the database without passwords.
- **Never commit** state files, `.terraform/` or `*.tfvars`. Do commit `.terraform.lock.hcl`. Add these to `.gitignore` before the first `terraform init`.
- **Our IP address** lets us connect to the database. It is a GitHub secret passed to Terraform, not a value in the repo. When it changes, update `terraform.tfvars` in both `infra` folders, apply `bootstrap`, and re-run the last CD run.

## Domain and DNS

Our domain is `piece-of-cake.app`, bought at Cloudflare on 2026-12-27 and renewed every year. A domain bought there has to keep its DNS there too. The records are in `infra/main/dns.tf`. Don't add them in the Cloudflare dashboard.

Terraform signs in to Cloudflare with a token. There are two, both only for this domain:

| GitHub secret | Where | Permissions | Used by |
|---|---|---|---|
| `CLOUDFLARE_API_TOKEN` | Environment `production` | DNS Edit, Zone Read | `deploy.yml`, after the approval |
| `CLOUDFLARE_PLAN_API_TOKEN` | Repository | DNS Read, Zone Read | `plan.yml`, on every pull request |

They are the only GitHub secrets we enter by hand. `bootstrap` creates the others, but its state would then contain the tokens. To replace a token, choose **Roll** in Cloudflare and save the new value in GitHub.

Records for Azure must be **DNS only** in Cloudflare (`proxied = false`), because Azure can't create or renew its free certificate through the proxy. The certificate also needs the API to be open to everyone.

We have two addresses, set up in `infra/main/addresses.tf`. `https://piece-of-cake.app` is for people, and `https://api.piece-of-cake.app` for other programs, such as the mobile app. Both lead to the same container, so each shows the web app and answers the API. The long address from Azure keeps working too. The `azurerm` provider can create the free certificates but not connect them to the addresses, so `azapi` does that.

They need [different records](https://learn.microsoft.com/en-us/azure/container-apps/custom-domains-managed-certificates):

| Address | Record | How Azure checks it for the certificate |
|---|---|---|
| `api.piece-of-cake.app` | CNAME, to the name of the app in Azure | It looks up the CNAME |
| `piece-of-cake.app` | A, to the IP address of the Container Apps environment. DNS allows no CNAME next to other records, and this name also has the one for our emails | It calls the address over HTTP |

The IP address stays the same as long as the environment exists. If it is ever created again, Terraform updates the record.

## Passwords

The few passwords we can't avoid are in Azure Key Vault, in `kv-pieceofcake`. `infra/bootstrap/key-vault.tf` creates it, but the passwords themselves are entered by hand and never reach Terraform. There are two, for Mailjet: `Email--UserName` is its API key, and `Email--Password` its secret key. Both are of the primary account, because our domain is validated there.

The Web API reads them for every email. So after a change in the Key Vault, the next email uses the new password, without a restart. It doesn't read them when it starts, so a problem with the Key Vault only stops the emails.

| Who | May |
|---|---|
| We | Read, add, change and delete passwords |
| `id-pieceofcake-webapi`, the account the Web API runs as | Only read them |
| The pipeline and pull requests | Nothing |

The pipeline could still get to them in one way: it may change the Web API, which can read them. That needs a merge to `main` and an approval.

They aren't secrets of the container app, because the plan job can read those, and so could code in a pull request.

## Known difficulties

- **The free database isn't supported by the `azurerm` provider.** `azurerm_mssql_database` has no setting for it, and would create a billed database. Use the `azapi` provider with [`useFreeLimit: true` and `freeLimitExhaustionBehavior: "AutoPause"`](https://learn.microsoft.com/en-us/azure/templates/microsoft.sql/servers/databases). Check the plan for both before the first apply, and check in the portal afterwards that the free offer is active.
- **The lock file needs Linux checksums too.** `terraform init` on Windows only adds the Windows ones, and the pipeline then refuses to run. After adding or updating a provider in `infra/main` or `infra/bootstrap`, run `terraform providers lock -platform=windows_amd64 -platform=linux_amd64` in that folder.
- **The database must exist before the migrator runs.** Otherwise the migrator creates one itself, and that one is billed.
- **Database users need a SQL script.** The migrator needs `db_ddladmin`, `db_datareader` and `db_datawriter`. The Web API only needs `db_datareader` and `db_datawriter`. Tested locally with these roles: the migrator can create everything, and the Web API can't change the schema. The script is `infra/main/database-users.sql`. We run it by hand in SSMS, once per database, because the pipeline would need the firewall opened for GitHub's runners. Only the server's Entra administrator can create these users. That is the group `sql-admins-pieceofcake` from `bootstrap`, with only us in it. Never add the app's identities to it.
- **The database accepts connections from all of Azure**, also from other customers, because the app has no fixed address there. They still need an account in our database, and there are no passwords to guess. Closing this needs a virtual network, which can cost extra.
- **What the migrator printed** is in the `log-pieceofcake` workspace in the portal, under Logs, a few minutes later: `ContainerAppConsoleLogs_CL | where ContainerJobName_s == "job-pieceofcake-migrator" | project TimeGenerated, Log_s | order by TimeGenerated asc`.
- **A probe can only call a page that is already released.** Terraform is applied before the image is updated, so a probe for a new page would first ask the old version, which doesn't have it. Release the page first, and the probe after that.
- **`terraform plan` on pull requests needs its own Azure sign-in.** Azure only trusts the exact branch, environment or event it was told about. So `id-pieceofcake-plan` from `bootstrap` is trusted for pull requests, and can only read. The `Reader` role isn't enough: Terraform also reads the secrets of container apps and jobs, so it has a small extra role for that. Ours have no secrets. If one is ever added, code in a pull request could read it.
- **The first push of a new image name fails with `denied`.** It happened once for each image. Re-run the failed job.

## Choices to make

1. **Database login.** Decided: managed identity, without passwords.
   - Managed identity, without passwords. `Microsoft.Data.SqlClient` 7 also needs the [`Microsoft.Data.SqlClient.Extensions.Azure`](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/azure-active-directory-authentication) package, on the same version. It is in the DAL project.
   - SQL logins with passwords. Works with the current code, but the passwords end up in the Terraform state.
2. **Images public or private.** Decided: public. The code is public too, and Azure needs no registry login.
3. **Region.** Decided: Poland Central. It is hard to change later. Checked for our subscription on 2026-12-25: West Europe [doesn't accept new customers](https://aka.ms/locationineligible), and North Europe and Germany West Central refuse new SQL servers. Poland Central, Sweden Central, Austria East, Italy North and France Central allow both storage and SQL.
4. **Approval before deploying.** Decided: a deployment waits for a click in GitHub, because the subscription has no spending limit. The GitHub environment is called `production`, and Azure trusts that exact name. Because Azure checks the environment and not the branch, the environment must only accept `main`.

[Pull request #2](https://github.com/KirilToshev/PieceOfCake/pull/2) is a closed draft of the whole setup. Use it to compare, not to copy: it has no migrator job, and makes the Web API the database administrator.

## Settings

| Setting | Web API | Migrator |
|---|---|---|
| `ConnectionStrings__SqlDatabase` | With the client id of `id-pieceofcake-webapi` | With the client id of `id-pieceofcake-migrator` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`, so links use the public https address, and the [limits](users.md) count per visitor. Without it, all visitors would share one count | |
| `Email__Host` and `Email__From` | Mailjet's server, and `noreply@piece-of-cake.app` | |
| `Email__KeyVault` and `Email__KeyVaultClientId` | Where the login for Mailjet is, and the client id of `id-pieceofcake-webapi`, which may read it | |
| Ingress | External, target port 8080 | None |

The connection string has no password: `Server=sql-pieceofcake.database.windows.net;Database=PieceOfCake;Authentication=Active Directory Managed Identity;User Id=<client id>;Encrypt=True;Connect Timeout=60`. Terraform builds it in `infra/main/container-apps.tf`. Use the identity's client id, not its object id. Leave `TrustServerCertificate` out, because Azure has a real certificate.

## Expect

- **Slow first request.** The API scales to zero, and the free database pauses after 15 minutes without use. The free offer [doesn't let us change that](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier). We noted 60 minutes before, but Microsoft's page now says 15 (checked on 2026-12-31). The connection already retries (`EnableRetryOnFailure`), but check that this is long enough.
- **API documentation.** Open [api.piece-of-cake.app/swagger](https://api.piece-of-cake.app/swagger) to read about the endpoints and try them, or use `PieceOfCake.WebApi.http`. Everyone can see it, because it only shows which endpoints exist, and the code is public anyway.
- **Paused at the limit.** The free amount is enough for about 55 hours awake a month. Every use keeps the database awake for at least 15 minutes, also when a stranger tries to sign in. When the amount is used up, nothing that needs the database works until the first day of the next month. No data is lost. The metric `free_amount_remaining` of the database shows what is left.
- **Pictures fill the database.** They are stored in it, about 0.3 MB each, and it has 32 GB. The code that stores them is in one place, `DishPictureRepository`. Move them to Azure Blob Storage at about 10 GB. When the database is full, nobody can save anything.
- **Costs at worst.** If bots keep the API awake for a whole month, it costs about $15 (checked on 2026-12-27), because only one copy runs. The budget alert warns us by email.
- **HTTPS.** Azure handles HTTPS and calls the container over HTTP. Tested locally with a simulated proxy: no redirect loop, and links use the public https address.
