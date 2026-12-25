# What the deploy identity may do. Everything else in the subscription stays closed to it.

# The app's resources go here. Created by bootstrap, because the identity can't create resource groups.
resource "azurerm_resource_group" "app" {
  name     = "rg-pieceofcake"
  location = azurerm_resource_group.bootstrap.location
}

# Create, change and delete anything in the app's resource group, but not give others access.
resource "azurerm_role_assignment" "deploy_app" {
  scope                = azurerm_resource_group.app.id
  role_definition_name = "Contributor"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}

# A separate container for the state of infra/main, so the pipeline can't touch bootstrap's state.
resource "azurerm_storage_container" "main_state" {
  name               = "tfstate-main"
  storage_account_id = azurerm_storage_account.state.id
}

resource "azurerm_role_assignment" "deploy_state" {
  scope                = azurerm_storage_container.main_state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}

# Lets us run plan for infra/main on our own computer, to read it before merging.
resource "azurerm_role_assignment" "our_main_state" {
  scope                = azurerm_storage_container.main_state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = data.azurerm_client_config.current.object_id
}
