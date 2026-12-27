# Our own address for the Web API, https://api.piece-of-cake.app. The long address from Azure keeps working too.
# piece-of-cake.app itself stays free for the web app.
locals {
  api_address = "api.${data.cloudflare_zone.main.name}"
}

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

  # The last step below fills these in.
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

# Connects the certificate to the address. The azurerm provider can't do that for a free certificate.
resource "azapi_update_resource" "api_certificate" {
  type        = "Microsoft.App/containerApps@2025-07-01"
  resource_id = azurerm_container_app.webapi.id

  body = {
    properties = {
      configuration = {
        ingress = {
          customDomains = [{
            name          = local.api_address
            bindingType   = "SniEnabled"
            certificateId = azurerm_container_app_environment_managed_certificate.api.id
          }]
        }
      }
    }
  }

  # Azure doesn't always return ids with the same capital letters.
  ignore_casing = true
}
