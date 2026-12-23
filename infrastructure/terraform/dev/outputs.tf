# Consumed by the deployment workflow (task 14) and docs/deploy/stage-1-azure.md.

output "resource_group_name" {
  value = data.azurerm_resource_group.this.name
}

output "api_container_app_name" {
  value = azurerm_container_app.api.name
}

output "worker_ocr_container_app_name" {
  value = azurerm_container_app.worker_ocr.name
}

output "api_url" {
  description = "Public API base URL."
  value       = "https://${azurerm_container_app.api.ingress[0].fqdn}"
}

output "static_web_app_name" {
  value = azurerm_static_web_app.panel.name
}

output "panel_url" {
  description = "Panel URL: add it to spa_redirect_uris in ../entra-id."
  value       = "https://${azurerm_static_web_app.panel.default_host_name}/"
}

output "panel_custom_url" {
  description = "Panel URL on the custom domain, when one is set."
  value       = var.panel_custom_domain == null ? null : "https://${var.panel_custom_domain}/"
}

output "sql_server_fqdn" {
  value = azurerm_mssql_server.this.fully_qualified_domain_name
}

output "sql_database_name" {
  value = azapi_resource.database.name
}

output "storage_blob_endpoint" {
  value = azurerm_storage_account.this.primary_blob_endpoint
}

output "servicebus_namespace_fqdn" {
  value = "${azurerm_servicebus_namespace.this.name}.servicebus.windows.net"
}

output "openai_endpoint" {
  value = azurerm_cognitive_account.openai.endpoint
}

output "cosmos_endpoint" {
  value = azurerm_cosmosdb_account.this.endpoint
}

output "api_identity_client_id" {
  description = "Client ID of id-docintel-api: SID of its database user (CREATE USER ... WITH SID, TYPE = E)."
  value       = azurerm_user_assigned_identity.api.client_id
}

output "worker_ocr_identity_client_id" {
  description = "Client ID of id-docintel-worker-ocr: SID of its database user."
  value       = azurerm_user_assigned_identity.worker_ocr.client_id
}
