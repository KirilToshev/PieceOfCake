# Application infrastructure. Applied by .github/workflows/deploy.yml on every push to main.
# Sized to stay inside the Azure free allowances.

terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.16"
    }
    azapi = {
      source  = "Azure/azapi"
      version = "~> 2.14"
    }
  }

  # Configured by the workflow.
  backend "azurerm" {}
}

provider "azurerm" {
  features {}
  resource_provider_registrations = "none" # Done once by bootstrap.sh.
}

provider "azapi" {}

data "azurerm_client_config" "current" {}

data "azurerm_resource_group" "app" {
  name = var.resource_group_name
}

locals {
  location = data.azurerm_resource_group.app.location
  # SQL server names must be unique across all of Azure.
  suffix = substr(sha256(data.azurerm_resource_group.app.id), 0, 10)
}

resource "azurerm_user_assigned_identity" "api" {
  name                = "id-pieceofcake-api"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = local.location
}
