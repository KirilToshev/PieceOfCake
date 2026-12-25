# No Log Analytics workspace, to avoid ingestion costs. Live logs still work:
#   az containerapp logs show -g rg-pieceofcake -n ca-pieceofcake-api --follow
resource "azurerm_container_app_environment" "main" {
  name                = "cae-pieceofcake"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = local.location

  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

resource "azurerm_container_app" "api" {
  name                         = "ca-pieceofcake-api"
  resource_group_name          = data.azurerm_resource_group.app.name
  container_app_environment_id = azurerm_container_app_environment.main.id
  workload_profile_name        = "Consumption"
  revision_mode                = "Single"

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.api.id]
  }

  ingress {
    external_enabled = true
    target_port      = 8080

    # The API has no login yet. Without a rule, everyone gets in.
    ip_security_restriction {
      name             = "allowed"
      action           = "Allow"
      ip_address_range = var.allowed_ip_range
    }

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0 # No cost while idle.
    max_replicas = 1 # Caps the cost of a traffic spike.

    container {
      name   = "api"
      image  = var.container_image
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name = "ConnectionStrings__SqlDatabase"
        value = join(";", [
          "Server=tcp:${azurerm_mssql_server.main.fully_qualified_domain_name},1433",
          "Database=${azapi_resource.database.name}",
          "Authentication=Active Directory Managed Identity",
          "User Id=${azurerm_user_assigned_identity.api.client_id}",
          "Encrypt=True",
          "Connect Timeout=60",
        ])
      }

      # Makes generated links use the public https address.
      env {
        name  = "ASPNETCORE_FORWARDEDHEADERS_ENABLED"
        value = "true"
      }

      startup_probe {
        transport               = "HTTP"
        path                    = "/healthz"
        port                    = 8080
        interval_seconds        = 3
        failure_count_threshold = 10
      }

      liveness_probe {
        transport        = "HTTP"
        path             = "/healthz"
        port             = 8080
        interval_seconds = 30
      }
    }
  }
}
