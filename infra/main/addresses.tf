# Our own addresses. Both lead to the same container, which serves the web app and the API:
# https://piece-of-cake.app is for people, and https://api.piece-of-cake.app for other programs, such as the Android app.
# The long address from Azure keeps working too.
locals {
  web_address = data.cloudflare_zone.main.name
  api_address = "api.${data.cloudflare_zone.main.name}"
}

# --- api.piece-of-cake.app ---

# Points our address to the app in Azure.
resource "cloudflare_dns_record" "api" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "CNAME"
  name    = local.api_address
  content = azurerm_container_app.webapi.ingress[0].fqdn
  ttl     = 1     # Automatic
  proxied = false # Through Cloudflare's proxy, Azure can't create or renew the certificate.
}

# Proves to Azure that the domain is ours. Otherwise anyone could claim our address for their own app.
resource "cloudflare_dns_record" "api_ownership" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "TXT"
  name    = "asuid.${local.api_address}"
  content = "\"${azurerm_container_app.webapi.custom_domain_verification_id}\""
  ttl     = 1
}

# Azure looks for the records at once, and refuses the address when it can't see them yet.
resource "terraform_data" "wait_for_dns" {
  triggers_replace = [cloudflare_dns_record.api.id, cloudflare_dns_record.api_ownership.id]

  provisioner "local-exec" {
    command = "sleep 60"
  }
}

# Tells the app its new name, still without a certificate.
resource "azurerm_container_app_custom_domain" "api" {
  name             = local.api_address
  container_app_id = azurerm_container_app.webapi.id

  depends_on = [terraform_data.wait_for_dns]

  # The last step in this file fills these in.
  lifecycle {
    ignore_changes = [certificate_binding_type, container_app_environment_certificate_id]
  }
}

# The free certificate for HTTPS. It can take several minutes. Azure renews it by itself.
resource "azurerm_container_app_environment_managed_certificate" "api" {
  name                         = "api"
  container_app_environment_id = azurerm_container_app_environment.main.id
  subject_name                 = local.api_address
  domain_control_validation    = "CNAME"

  depends_on = [azurerm_container_app_custom_domain.api]
}

# --- piece-of-cake.app ---
# The same steps, except for two things: the kind of record, and how Azure checks the address for the certificate.

# DNS allows no CNAME for the domain itself, because it has other records too, such as the one for our emails.
# So this one has the IP address of the environment. It only changes if we create the environment again.
resource "cloudflare_dns_record" "web" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "A"
  name    = local.web_address
  content = azurerm_container_app_environment.main.static_ip_address
  ttl     = 1
  proxied = false
}

resource "cloudflare_dns_record" "web_ownership" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "TXT"
  name    = "asuid.${local.web_address}"
  content = "\"${azurerm_container_app.webapi.custom_domain_verification_id}\""
  ttl     = 1
}

resource "terraform_data" "wait_for_web_dns" {
  triggers_replace = [cloudflare_dns_record.web.id, cloudflare_dns_record.web_ownership.id]

  provisioner "local-exec" {
    command = "sleep 60"
  }
}

resource "azurerm_container_app_custom_domain" "web" {
  name             = local.web_address
  container_app_id = azurerm_container_app.webapi.id

  depends_on = [terraform_data.wait_for_web_dns]

  lifecycle {
    ignore_changes = [certificate_binding_type, container_app_environment_certificate_id]
  }
}

# There is no CNAME to check, so Azure proves over HTTP that the address leads to our app.
resource "azurerm_container_app_environment_managed_certificate" "web" {
  name                         = "web"
  container_app_environment_id = azurerm_container_app_environment.main.id
  subject_name                 = local.web_address
  domain_control_validation    = "HTTP"

  depends_on = [azurerm_container_app_custom_domain.web]
}

# --- Both ---

# Connects each certificate to its address. The azurerm provider can't do that for a free certificate.
# One step for both, because Azure keeps them in one list. Two steps would each see the other address as a mistake.
resource "azapi_update_resource" "certificates" {
  type        = "Microsoft.App/containerApps@2025-07-01"
  resource_id = azurerm_container_app.webapi.id

  body = {
    properties = {
      configuration = {
        ingress = {
          customDomains = [
            {
              name          = local.api_address
              bindingType   = "SniEnabled"
              certificateId = azurerm_container_app_environment_managed_certificate.api.id
            },
            {
              name          = local.web_address
              bindingType   = "SniEnabled"
              certificateId = azurerm_container_app_environment_managed_certificate.web.id
            },
          ]
        }
      }
    }
  }

  # Azure doesn't always return ids with the same capital letters.
  ignore_casing = true
}

# This step had another name when there was only one address. Without this, Terraform would delete it and make a new one.
moved {
  from = azapi_update_resource.api_certificate
  to   = azapi_update_resource.certificates
}
