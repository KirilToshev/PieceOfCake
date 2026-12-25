resource "azurerm_mssql_server" "main" {
  name                = "sql-pieceofcake-${local.suffix}"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = local.location
  version             = "12.0"
  minimum_tls_version = "1.2"

  # No SQL passwords exist: the API signs in with its managed identity.
  azuread_administrator {
    login_username              = azurerm_user_assigned_identity.api.name
    object_id                   = azurerm_user_assigned_identity.api.principal_id
    tenant_id                   = data.azurerm_client_config.current.tenant_id
    azuread_authentication_only = true
  }
}

# This special range means "any Azure service". Container Apps has no fixed outbound IP on
# the free setup, so the database is protected by sign-in rather than by network.
resource "azurerm_mssql_firewall_rule" "azure_services" {
  name             = "AllowAllWindowsAzureIps"
  server_id        = azurerm_mssql_server.main.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

# Uses azapi because azurerm_mssql_database cannot turn on the free offer.
resource "azapi_resource" "database" {
  type      = "Microsoft.Sql/servers/databases@2023-08-01"
  name      = "PieceOfCake"
  parent_id = azurerm_mssql_server.main.id
  location  = local.location

  body = {
    sku = {
      name     = "GP_S_Gen5"
      tier     = "GeneralPurpose"
      family   = "Gen5"
      capacity = 2
    }
    properties = {
      useFreeLimit = true
      # Pause until next month instead of billing. Do not change to BillOverUsage:
      # Azure does not allow switching back.
      freeLimitExhaustionBehavior      = "AutoPause"
      minCapacity                      = 0.5
      autoPauseDelay                   = 15
      maxSizeBytes                     = 34359738368 # 32 GB
      requestedBackupStorageRedundancy = "Local"
    }
  }

  lifecycle {
    prevent_destroy = true # A change that would delete the data fails the deployment.
  }
}
