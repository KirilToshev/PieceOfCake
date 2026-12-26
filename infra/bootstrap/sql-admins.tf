provider "azuread" {}

# Administrators of the database server. Only us: the pipeline and the app don't need it.
resource "azuread_group" "sql_admins" {
  display_name     = "sql-admins-pieceofcake"
  security_enabled = true
  owners           = [data.azurerm_client_config.current.object_id]
  members          = [data.azurerm_client_config.current.object_id]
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

# The same for the plan job in ci.yml, which doesn't use the production environment.
resource "github_actions_variable" "sql_admin_group_id" {
  repository    = "PieceOfCake"
  variable_name = "SQL_ADMIN_GROUP_ID"
  value         = azuread_group.sql_admins.object_id
}
