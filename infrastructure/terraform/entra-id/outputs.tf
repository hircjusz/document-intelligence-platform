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
