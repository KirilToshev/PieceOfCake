# Applied by hand from our own computer. Creates what the pipeline needs before it can run.

terraform {
  required_version = "~> 1.17"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.16"
    }

    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.10"
    }

    github = {
      source  = "integrations/github"
      version = "~> 6.13"
    }
  }
}

provider "azurerm" {
  features {
    storage {
      # Only create the storage, don't look inside it. That needs a permission we don't have yet.
      data_plane_available = false
    }
  }

  # Azure services start switched off in a new subscription. Switching them on is free.
  # The pipeline can't do this itself, so add what infra/main needs here too.
  resource_providers_to_register = [
    "Microsoft.App",
    "Microsoft.KeyVault",
    "Microsoft.ManagedIdentity",
    "Microsoft.OperationalInsights",
    "Microsoft.Sql",
    "Microsoft.Storage",
  ]

  # Reach the storage with an Azure sign-in instead of a key.
  storage_use_azuread = true
}

resource "azurerm_resource_group" "bootstrap" {
  name     = "rg-pieceofcake-bootstrap"
  location = "polandcentral"
}

# Holds the Terraform state. The name must be unique in all of Azure.
resource "azurerm_storage_account" "state" {
  name                = "stpieceofcaketfstate"
  resource_group_name = azurerm_resource_group.bootstrap.name
  location            = azurerm_resource_group.bootstrap.location

  account_tier             = "Standard"
  account_replication_type = "LRS"

  # State can contain secrets: no public files, and no access keys that could leak.
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false

  blob_properties {
    # Keeps older versions, so a broken state can be restored.
    versioning_enabled = true
  }
}

resource "azurerm_storage_container" "state" {
  name               = "tfstate"
  storage_account_id = azurerm_storage_account.state.id
}

# Whoever is signed in when this runs.
data "azurerm_client_config" "current" {}

# Owning the subscription lets us manage the storage, but not read the files in it.
resource "azurerm_role_assignment" "state_access" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = data.azurerm_client_config.current.object_id
}
