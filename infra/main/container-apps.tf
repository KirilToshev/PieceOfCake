# Keeps what the containers print, so we can see why something failed.
resource "azurerm_log_analytics_workspace" "main" {
  name                = "log-pieceofcake"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location

  # The first 5 GB a month are free. At this limit it can't reach 5 GB.
  daily_quota_gb = 0.1
}

# Where the migrator and the Web API run. It costs nothing by itself.
resource "azurerm_container_app_environment" "main" {
  name                = "cae-pieceofcake"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location

  logs_destination           = "log-analytics"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.main.id

  # Only pay for what runs, after the free monthly amount. Other types have a fixed price.
  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

locals {
  # Has no password. Each program adds the client id of its own identity.
  # The long timeout gives a paused database time to wake up.
  connection_string = join(";", [
    "Server=${azurerm_mssql_server.main.fully_qualified_domain_name}",
    "Database=${azapi_resource.database.name}",
    "Authentication=Active Directory Managed Identity",
    "Encrypt=True",
    "Connect Timeout=60",
  ])
}

# Updates the database and exits. The pipeline starts it on every deployment.
resource "azurerm_container_app_job" "migrator" {
  name                         = "job-pieceofcake-migrator"
  resource_group_name          = data.azurerm_resource_group.app.name
  location                     = data.azurerm_resource_group.app.location
  container_app_environment_id = azurerm_container_app_environment.main.id
  workload_profile_name        = "Consumption"

  replica_timeout_in_seconds = 300
  replica_retry_limit        = 1

  # Only runs when something starts it.
  manual_trigger_config {}

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.migrator.id]
  }

  template {
    container {
      name = "migrator"
      # Microsoft's sample, only to create the job. The pipeline puts in our own image.
      image  = "mcr.microsoft.com/k8se/quickstart-jobs:latest"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__SqlDatabase"
        value = "${local.connection_string};User Id=${azurerm_user_assigned_identity.migrator.client_id}"
      }
    }
  }

  # Otherwise Terraform would put the sample back on every deployment.
  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}
