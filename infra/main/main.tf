# The app's resources in Azure, and the DNS records of our domain. Applied by the pipeline, not by hand.

terraform {
  required_version = "~> 1.17"

  required_providers {
    azapi = {
      source  = "azure/azapi"
      version = "~> 2.14"
    }

    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.16"
    }

    cloudflare = {
      source  = "cloudflare/cloudflare"
      version = "~> 5.30"
    }
  }

  backend "azurerm" {
    storage_account_name = "stpieceofcaketfstate"
    container_name       = "tfstate-main"
    key                  = "main.tfstate"
    use_azuread_auth     = true
  }
}

provider "azurerm" {
  features {}
}

# Reaches Azure settings that azurerm doesn't have.
provider "azapi" {}

# Created by infra/bootstrap. Everything here goes into it.
data "azurerm_resource_group" "app" {
  name = "rg-pieceofcake"
}
