provider "azuread" {}

# Administrators of the database server: us, and the pipeline that will set up the app's accounts.
# The app itself must never be in this group.
resource "azuread_group" "sql_admins" {
  display_name     = "sql-admins-pieceofcake"
  security_enabled = true
  owners           = [data.azurerm_client_config.current.object_id]

  members = [
    data.azurerm_client_config.current.object_id,
    azurerm_user_assigned_identity.deploy.principal_id,
  ]
}

# infra/main needs the group's id. The pipeline reads it from GitHub, we read it from the output.
resource "github_actions_environment_variable" "sql_admin_group_id" {
  repository    = github_repository_environment.production.repository
  environment   = github_repository_environment.production.environment
  variable_name = "SQL_ADMIN_GROUP_ID"
  value         = azuread_group.sql_admins.object_id
}

output "sql_admin_group_id" {
  value = azuread_group.sql_admins.object_id
}
