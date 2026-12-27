# A safe for the few passwords that we can't avoid, such as the Mailjet key.
# Here and not in infra/main, because the pipeline may not give others access. That is also safer:
# the pipeline and pull requests can't open the safe. Only we and the Web API can.
resource "azurerm_key_vault" "main" {
  # The name must be unique in all of Azure.
  name                = "kv-pieceofcake"
  resource_group_name = azurerm_resource_group.bootstrap.name
  location            = azurerm_resource_group.bootstrap.location
  tenant_id           = data.azurerm_client_config.current.tenant_id
  sku_name            = "standard"

  # Access is given with roles, like the ones below. The older way lets people who manage the safe open it too.
  rbac_authorization_enabled = true

  # Deleted passwords can be restored for a week.
  soft_delete_retention_days = 7
}

# Lets us put passwords in. Owning the subscription isn't enough for that.
resource "azurerm_role_assignment" "our_secrets" {
  scope                = azurerm_key_vault.main.id
  role_definition_name = "Key Vault Secrets Officer"
  principal_id         = data.azurerm_client_config.current.object_id
}

# The account the Web API runs as. infra/main creates it, so on a fresh start that has to be applied before this.
data "azurerm_user_assigned_identity" "webapi" {
  name                = "id-pieceofcake-webapi"
  resource_group_name = azurerm_resource_group.app.name
}

# Lets the Web API read the passwords, but not change them.
resource "azurerm_role_assignment" "webapi_secrets" {
  scope                = azurerm_key_vault.main.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = data.azurerm_user_assigned_identity.webapi.principal_id
}
