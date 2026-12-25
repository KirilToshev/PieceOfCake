#!/usr/bin/env bash
# One-time Azure setup. Run it in Azure Cloud Shell (bash), or anywhere that has Terraform
# and the Azure CLI after `az login`. Safe to run again.
# Usage: ./infra/bootstrap.sh [budget-alert-email]
set -euo pipefail

location="${LOCATION:-westeurope}"
email="${1:-}"
state_group="rg-pieceofcake-tfstate"

ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)
ARM_TENANT_ID=$(az account show --query tenantId -o tsv)
export ARM_SUBSCRIPTION_ID ARM_TENANT_ID
echo "Subscription: $(az account show --query name -o tsv)"

# The pipeline can only access one resource group, so it cannot register these itself.
for provider in Microsoft.App Microsoft.Sql Microsoft.Storage Microsoft.ManagedIdentity Microsoft.Consumption; do
  echo "Registering $provider..."
  az provider register --namespace "$provider" --wait
done

# Terraform keeps track of what it created in this storage account, so the account has to
# exist before Terraform can run. Its name must be unique across all of Azure.
state_account="stpoctf$(printf %s "$ARM_SUBSCRIPTION_ID" | sha256sum | cut -c1-14)"
echo "Creating state storage $state_account..."
az group create --name "$state_group" --location "$location" --output none
az storage account create --name "$state_account" --resource-group "$state_group" \
  --location "$location" --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 \
  --allow-blob-public-access false --output none
az storage account blob-service-properties update --account-name "$state_account" \
  --resource-group "$state_group" --enable-versioning true --output none
ARM_ACCESS_KEY=$(az storage account keys list --account-name "$state_account" \
  --resource-group "$state_group" --query '[0].value' -o tsv)
export ARM_ACCESS_KEY
for container in bootstrap main; do
  az storage container create --name "$container" --account-name "$state_account" \
    --account-key "$ARM_ACCESS_KEY" --output none
done
account_id=$(az storage account show --name "$state_account" --resource-group "$state_group" --query id -o tsv)

cd "$(dirname "$0")/bootstrap"
terraform init -input=false -reconfigure \
  -backend-config="storage_account_name=$state_account" \
  -backend-config="container_name=bootstrap" \
  -backend-config="key=terraform.tfstate"
terraform apply -input=false -auto-approve \
  -var "location=$location" \
  -var "budget_email=$email" \
  -var "main_state_container_id=$account_id/blobServices/default/containers/main"

cat <<EOF

Add these as repository variables in GitHub
(Settings > Secrets and variables > Actions > Variables):

AZURE_CLIENT_ID       = $(terraform output -raw client_id)
AZURE_TENANT_ID       = $ARM_TENANT_ID
AZURE_SUBSCRIPTION_ID = $ARM_SUBSCRIPTION_ID
AZURE_RESOURCE_GROUP  = $(terraform output -raw resource_group)
AZURE_STATE_ACCOUNT   = $state_account

Add this as a repository secret (same page, Secrets tab), so it stays hidden in the logs:

API_ALLOWED_IP_RANGE  = your public IPv4 address followed by /32, e.g. 203.0.113.7/32
EOF
