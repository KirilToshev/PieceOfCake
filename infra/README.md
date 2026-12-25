# Hosting

The API runs on Azure Container Apps with an Azure SQL Database, both inside their free allowances.
The infrastructure is written in Terraform.

| File | What it does |
|---|---|
| `bootstrap.sh`, `bootstrap/` | One-time setup: Terraform state storage, resource group, GitHub's Azure identity, optional budget alert |
| `main/` | The API and database, deployed by the pipeline |
| `.github/workflows/ci.yml` | Builds, tests and validates the Terraform on every pull request |
| `.github/workflows/deploy.yml` | On every push to `main`: runs CI, publishes the image, deploys, checks that other addresses are refused |

## First-time setup

1. Create an Azure account. You must be Owner of the subscription.
2. Open [Azure Cloud Shell](https://shell.azure.com) (bash) and run the following. The email is for budget alerts and is optional.

   ```bash
   git clone https://github.com/KirilToshev/PieceOfCake.git && cd PieceOfCake && ./infra/bootstrap.sh you@example.com
   ```

   To use another region, put `LOCATION=northeurope` before `./infra/bootstrap.sh`.
3. Add the five printed values in GitHub under **Settings > Secrets and variables > Actions > Variables**. They are identifiers, not secrets. Until they exist, the deploy jobs are skipped. Also add the `API_ALLOWED_IP_RANGE` secret: your public IPv4 address followed by `/32`.
4. Run the **Deploy** workflow from the Actions tab. The first run stops at "Check that the image is public", because new packages start out private. Open the package from your GitHub profile, set its visibility to public, and re-run the failed job.

The API address is in the summary of the workflow run.

## Not done yet

See [docs/azure.md](../docs/azure.md) for the full plan. **Requests that use the database fail until the first point is done**, because nothing creates the tables.

- Run `PieceOfCake.DbMigrator` as a Container Apps job before updating the API
- Separate database users with limited roles. For now the API is the database administrator
- `terraform plan` on pull requests, and GitHub settings in Terraform
- Check after a deployment that the API is healthy

## Good to know

- **Access:** only `API_ALLOWED_IP_RANGE` can reach the API. If your address changes, update the secret and run the Deploy workflow.
- **Idle:** the API stops when unused and the database pauses after 15 minutes, so the first request afterwards is slow.
- **Free database limit:** when the monthly allowance runs out, the database pauses until next month. It does not bill.
- **Terraform state:** the storage account that holds it is not covered by an ongoing free allowance, but a few small files normally cost less than a cent a month.
- **Budget:** alerts are emails only. They do not stop spending.
- **Database access:** there are no SQL passwords. The API's managed identity is the server administrator. To connect yourself, change the Microsoft Entra admin of the SQL server in the Azure portal; the next deployment sets it back.
- **Azure sign-in fails with "no matching federated identity":** the subject in the error must equal `repo:KirilToshev/PieceOfCake:ref:refs/heads/main`. Renaming or transferring the repository changes it.

## Remove everything

```bash
az group delete --name rg-pieceofcake && az group delete --name rg-pieceofcake-tfstate
```
