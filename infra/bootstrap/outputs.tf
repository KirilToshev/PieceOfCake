output "client_id" {
  value = azurerm_user_assigned_identity.github.client_id
}

output "resource_group" {
  value = azurerm_resource_group.app.name
}
