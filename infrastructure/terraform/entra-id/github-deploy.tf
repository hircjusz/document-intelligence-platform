# Deployment identity for GitHub Actions (ADR 0011) and the Azure SQL Entra admin group (ADR 0012).
# OIDC workload identity federation: GitHub issues a token for a job in the `dev` environment of this
# repository and Entra exchanges it for a short-lived Azure token. No client secret exists.
# Azure role assignments for this identity are made in ../bootstrap (they need the resource groups).

data "azuread_client_config" "current" {}

resource "azuread_application_registration" "github_deploy" {
  display_name     = "${var.name_prefix}-github-deploy"
  description      = "GitHub Actions deployment identity for ${var.github_repository} (OIDC, no secret)."
  sign_in_audience = "AzureADMyOrg"
}

resource "azuread_service_principal" "github_deploy" {
  client_id = azuread_application_registration.github_deploy.client_id
}

# Only jobs that run in the `dev` environment (restricted to the main branch in the repository
# settings) can sign in. Pull request jobs get no Azure access.
resource "azuread_application_federated_identity_credential" "github_dev" {
  application_id = azuread_application_registration.github_deploy.id
  display_name   = "github-environment-dev"
  description    = "GitHub Actions jobs in the dev environment of ${var.github_repository}."
  audiences      = ["api://AzureADTokenExchange"]
  issuer         = "https://token.actions.githubusercontent.com"
  subject        = "${var.github_oidc_subject_repository}:environment:dev"
}

# Entra admin of the Azure SQL logical server (Entra-only authentication). Members: the owner
# (whoever applies this configuration) and the deployment identity, so migrations and database
# users can be created from GitHub Actions (Stage 1 task 14).
resource "azuread_group" "sql_admins" {
  display_name     = "${var.name_prefix}-sql-admins"
  description      = "Entra admins of the Document Intelligence Azure SQL server."
  security_enabled = true
  owners           = [data.azuread_client_config.current.object_id]
  members = [
    data.azuread_client_config.current.object_id,
    azuread_service_principal.github_deploy.object_id,
  ]
}
