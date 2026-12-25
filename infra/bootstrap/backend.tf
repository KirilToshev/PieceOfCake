terraform {
  backend "azurerm" {
    storage_account_name = "stpieceofcaketfstate"
    container_name       = "tfstate"
    key                  = "bootstrap.tfstate"
    use_azuread_auth     = true
  }
}
