variable "sql_admin_group_id" {
  description = "The Entra group that administers the database server. An output of infra/bootstrap."
  type        = string
}

# Closed to everyone, except for the firewall rules below.
resource "azurerm_mssql_server" "main" {
  name                = "sql-pieceofcake"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
  version             = "12.0"

  azuread_administrator {
    login_username = "sql-admins-pieceofcake"
    object_id      = var.sql_admin_group_id

    # No passwords: only Azure sign-ins work.
    azuread_authentication_only = true
  }
}

# Made with azapi, because azurerm has no setting for the free offer and would create a paid database.
resource "azapi_resource" "database" {
  type      = "Microsoft.Sql/servers/databases@2023-08-01"
  name      = "PieceOfCake"
  parent_id = azurerm_mssql_server.main.id
  location  = azurerm_mssql_server.main.location

  body = {
    sku = {
      name     = "GP_S_Gen5"
      tier     = "GeneralPurpose"
      family   = "Gen5"
      capacity = 2
    }
    properties = {
      createMode                       = "Default"
      maxSizeBytes                     = 34359738368 # 32 GB
      requestedBackupStorageRedundancy = "Local"

      # Free, and paused at the monthly limit instead of billed. Never change these two.
      useFreeLimit                = true
      freeLimitExhaustionBehavior = "AutoPause"
    }
  }

  # Refuse any plan that would delete the data.
  lifecycle {
    prevent_destroy = true
  }
}

variable "our_ip_address" {
  description = "Our public IP address. Set it in terraform.tfvars, which stays out of git."
  type        = string
  sensitive   = true
}

# Lets our own computer connect, for example with SSMS.
resource "azurerm_mssql_firewall_rule" "our_computer" {
  name             = "our-computer"
  server_id        = azurerm_mssql_server.main.id
  start_ip_address = var.our_ip_address
  end_ip_address   = var.our_ip_address
}

# Lets the app connect, because its address in Azure isn't fixed.
# This address stands for all of Azure, also other customers. They still need an account in our database.
resource "azurerm_mssql_firewall_rule" "azure_services" {
  name             = "azure-services"
  server_id        = azurerm_mssql_server.main.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}
