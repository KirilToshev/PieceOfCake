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

# What the plan identity may do: look at the app's resources, but not change them.
resource "azurerm_role_assignment" "plan_app" {
  scope                = azurerm_resource_group.app.id
  role_definition_name = "Reader"
  principal_id         = azurerm_user_assigned_identity.plan.principal_id
}

# Terraform also reads the secrets of container apps and jobs, and fails if it can't. Reader doesn't allow that.
# Ours have no secrets. Remember this role before adding one, because pull requests could then read it.
resource "azurerm_role_definition" "read_container_app_secrets" {
  name              = "PieceOfCake container app secrets reader"
  scope             = azurerm_resource_group.app.id
  assignable_scopes = [azurerm_resource_group.app.id]

  permissions {
    actions = [
      "Microsoft.App/containerApps/listSecrets/action",
      "Microsoft.App/jobs/listSecrets/action",
    ]
  }
}

resource "azurerm_role_assignment" "plan_container_app_secrets" {
  scope              = azurerm_resource_group.app.id
  role_definition_id = azurerm_role_definition.read_container_app_secrets.role_definition_resource_id
  principal_id       = azurerm_user_assigned_identity.plan.principal_id
}

# Read the state of infra/main, but not write it. So plan can't lock the state either, and must run with -lock=false.
resource "azurerm_role_assignment" "plan_state" {
  scope                = azurerm_storage_container.main_state.id
  role_definition_name = "Storage Blob Data Reader"
  principal_id         = azurerm_user_assigned_identity.plan.principal_id
}
