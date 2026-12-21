# Entra ID app registrations for Stage 1 (ADR 0006, ADR 0015, docs/deploy/entra-id.md).
# The deployment identity and the SQL admin group are in github-deploy.tf (ADR 0011, ADR 0012).
# Applied once by the owner, separately from the Azure resources: creating app registrations
# needs directory rights that the GitHub Actions deployment identity does not have (ADR 0011).

locals {
  scope_value = "Documents.ReadWrite"
}

# --- API: validates bearer tokens, exposes one delegated scope -----------------------------

resource "azuread_application_registration" "api" {
  display_name     = "${var.name_prefix}-api"
  description      = "Document Intelligence Platform API (token audience)."
  sign_in_audience = var.sign_in_audience
  # v2 tokens are required for personal Microsoft accounts; audience = client ID.
  requested_access_token_version = 2
}

# Personal Microsoft accounts allow only api://<client id> (or a verified domain) as identifier URI.
resource "azuread_application_identifier_uri" "api" {
  application_id = azuread_application_registration.api.id
  identifier_uri = "api://${azuread_application_registration.api.client_id}"
}

resource "random_uuid" "documents_scope" {}

resource "azuread_application_permission_scope" "documents" {
  application_id = azuread_application_registration.api.id
  scope_id       = random_uuid.documents_scope.result
  value          = local.scope_value
  type           = "User"

  admin_consent_display_name = "Read and manage documents"
  admin_consent_description  = "Lets the panel upload, read, search and manage documents in the workspace on behalf of the signed-in user."
  user_consent_display_name  = "Read and manage your documents"
  user_consent_description   = "Lets the panel upload, read, search and manage documents in the workspace on your behalf."
}

resource "azuread_service_principal" "api" {
  client_id = azuread_application_registration.api.client_id
}

# --- SPA: public client (authorization code + PKCE), requests the API scope ---------------

resource "azuread_application_registration" "spa" {
  display_name                   = "${var.name_prefix}-panel"
  description                    = "Document Intelligence Platform web panel (MSAL, public client)."
  sign_in_audience               = var.sign_in_audience
  requested_access_token_version = 2
}

resource "azuread_application_redirect_uris" "spa" {
  application_id = azuread_application_registration.spa.id
  type           = "SPA"
  redirect_uris  = var.spa_redirect_uris
}

resource "azuread_application_api_access" "spa_to_api" {
  application_id = azuread_application_registration.spa.id
  api_client_id  = azuread_application_registration.api.client_id
  scope_ids      = [azuread_application_permission_scope.documents.scope_id]
}

# The panel gets the scope without a consent prompt.
resource "azuread_application_pre_authorized" "spa" {
  application_id       = azuread_application_registration.api.id
  authorized_client_id = azuread_application_registration.spa.client_id
  permission_ids       = [azuread_application_permission_scope.documents.scope_id]
}

resource "azuread_service_principal" "spa" {
  client_id = azuread_application_registration.spa.client_id
}
