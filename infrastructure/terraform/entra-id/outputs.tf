output "tenant_id" {
  description = "Tenant the registrations live in."
  value       = var.tenant_id
}

output "api_client_id" {
  description = "API app registration client ID: AzureAd__ClientId of the API container app."
  value       = azuread_application_registration.api.client_id
}

output "api_scope" {
  description = "Scope the panel requests with MSAL."
  value       = "${azuread_application_identifier_uri.api.identifier_uri}/${local.scope_value}"
}

output "spa_client_id" {
  description = "Panel app registration client ID (MSAL clientId)."
  value       = azuread_application_registration.spa.client_id
}

output "github_deploy_client_id" {
  description = "Deployment identity client ID: GitHub variable AZURE_CLIENT_ID (ADR 0011)."
  value       = azuread_application_registration.github_deploy.client_id
}

output "github_deploy_object_id" {
  description = "Deployment identity service principal object ID (role assignments in ../bootstrap)."
  value       = azuread_service_principal.github_deploy.object_id
}

output "sql_admin_group_name" {
  description = "Entra group that administers the Azure SQL server."
  value       = azuread_group.sql_admins.display_name
}

output "sql_admin_group_object_id" {
  description = "Object ID of the SQL admin group: sql_admin_group_object_id in ../dev/terraform.tfvars."
  value       = azuread_group.sql_admins.object_id
}
