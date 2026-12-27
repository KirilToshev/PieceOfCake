# The Web API. Only open to our own computer until the user accounts are finished.
resource "azurerm_container_app" "webapi" {
  name                         = "ca-pieceofcake-webapi"
  resource_group_name          = data.azurerm_resource_group.app.name
  container_app_environment_id = azurerm_container_app_environment.main.id
  workload_profile_name        = "Consumption"

  # A new version replaces the old one, once it has started.
  revision_mode = "Single"

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.webapi.id]
  }

  # The public address. Azure handles HTTPS and calls the container over HTTP.
  ingress {
    external_enabled = true
    target_port      = 8080

    # Everyone else gets a 403. Without a rule, everyone gets in, and could register and guess passwords.
    # Finish the steps before "Remove the IP restriction" in TODO.md first.
    ip_security_restriction {
      name             = "our-computer"
      action           = "Allow"
      ip_address_range = "${var.our_ip_address}/32"
    }

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    # Stops when nobody uses it, so it costs nothing then. The next request starts it again.
    min_replicas = 0
    # The app counts its rate limits in memory, so a second copy would double them.
    max_replicas = 1

    container {
      name = "webapi"
      # An earlier version, only to create the app. The pipeline puts in the current one.
      image  = "ghcr.io/kiriltoshev/pieceofcake-webapi:8a211263a6b2fa8a2dc1d72d7305bd27ff60bdf9"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__SqlDatabase"
        value = "${local.connection_string};User Id=${azurerm_user_assigned_identity.webapi.client_id}"
      }

      # Makes links in the responses use the public https address, and tells the app the address of the visitor.
      # Without it, all visitors would share one rate limit.
      env {
        name  = "ASPNETCORE_FORWARDEDHEADERS_ENABLED"
        value = "true"
      }

      # Sends our emails through Mailjet, over an encrypted connection.
      env {
        name  = "Email__Host"
        value = "in-v3.mailjet.com"
      }

      env {
        name  = "Email__From"
        value = "PieceOfCake <noreply@${data.cloudflare_zone.main.name}>"
      }

      # Where the user name and password for Mailjet are, and the account that may read them.
      # Never put the password itself here, because pull requests could read it.
      env {
        name  = "Email__KeyVault"
        value = "https://kv-pieceofcake.vault.azure.net/"
      }

      env {
        name  = "Email__KeyVaultClientId"
        value = azurerm_user_assigned_identity.webapi.client_id
      }

      # Azure calls /health to see how the app is doing. The IP rule above doesn't apply to these calls.
      # Has it started? Asked every second, so waking up stays fast. Gives up after about a minute.
      startup_probe {
        transport               = "HTTP"
        port                    = 8080
        path                    = "/health"
        interval_seconds        = 1
        timeout                 = 3
        failure_count_threshold = 60
      }

      # Can it take requests? If not, it gets none. A new version only replaces the old one after a yes.
      readiness_probe {
        transport               = "HTTP"
        port                    = 8080
        path                    = "/health"
        interval_seconds        = 5
        timeout                 = 5
        success_count_threshold = 1 # The default of 3 would make every wake-up slower.
        failure_count_threshold = 3
      }

      # Does it still answer? After three times no, Azure restarts it.
      liveness_probe {
        transport               = "HTTP"
        port                    = 8080
        path                    = "/health"
        interval_seconds        = 10
        timeout                 = 5
        failure_count_threshold = 3
      }
    }
  }

  # Otherwise Terraform would put the earlier version back on every deployment.
  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}

output "webapi_url" {
  value = "https://${azurerm_container_app.webapi.ingress[0].fqdn}"
}
