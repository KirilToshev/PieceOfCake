# One-time setup, run by a person through ../bootstrap.sh. Creates the resource group and
# the identity GitHub Actions signs in with. Everything else is in ../main.

terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.16"
    }
  }

  # Configured by bootstrap.sh.
  backend "azurerm" {}
}

provider "azurerm" {
  features {}
  resource_provider_registrations = "none" # bootstrap.sh does this.
}

data "azurerm_client_config" "current" {}

locals {
  subscription_id = "/subscriptions/${data.azurerm_client_config.current.subscription_id}"
}

resource "azurerm_resource_group" "app" {
  name     = "rg-pieceofcake"
  location = var.location
}

resource "azurerm_user_assigned_identity" "github" {
  name                = "id-pieceofcake-github"
  resource_group_name = azurerm_resource_group.app.name
  location            = azurerm_resource_group.app.location
}

# Lets GitHub Actions sign in without a stored password, from one branch only.
resource "azurerm_federated_identity_credential" "github" {
  name                      = "github-${var.github_branch}"
  user_assigned_identity_id = azurerm_user_assigned_identity.github.id
  issuer                    = "https://token.actions.githubusercontent.com"
  subject                   = "repo:${var.github_repository}:ref:refs/heads/${var.github_branch}"
  audience                  = ["api://AzureADTokenExchange"]
}

resource "azurerm_role_assignment" "github_app" {
  scope                = azurerm_resource_group.app.id
  role_definition_name = "Contributor"
  principal_id         = azurerm_user_assigned_identity.github.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "github_state" {
  scope                = var.main_state_container_id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azurerm_user_assigned_identity.github.principal_id
  principal_type       = "ServicePrincipal"
}

# Only sends emails. Azure budgets do not stop spending.
resource "azurerm_consumption_budget_subscription" "alert" {
  count = var.budget_email == "" ? 0 : 1

  name            = "pieceofcake"
  subscription_id = local.subscription_id
  amount          = var.budget_amount
  time_grain      = "Monthly"

  time_period {
    start_date = formatdate("YYYY-MM-01'T00:00:00Z'", timestamp())
  }

  notification {
    operator       = "GreaterThan"
    threshold      = 50
    threshold_type = "Actual"
    contact_emails = [var.budget_email]
  }

  notification {
    operator       = "GreaterThan"
    threshold      = 100
    threshold_type = "Forecasted"
    contact_emails = [var.budget_email]
  }

  lifecycle {
    ignore_changes = [time_period] # Keep the original start date on later runs.
  }
}
