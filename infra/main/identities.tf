# Each program signs in with its own Azure account, without a password.
# What they may do in the database is set by database-users.sql.

resource "azurerm_user_assigned_identity" "migrator" {
  name                = "id-pieceofcake-migrator"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
}

resource "azurerm_user_assigned_identity" "webapi" {
  name                = "id-pieceofcake-webapi"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
}
