# One-time setup applied by the owner (docs/deploy/stage-1-azure.md, ADR 0011):
# - the storage account that holds the Terraform state of the environments (../dev);
# - the environment resource group, created empty, so the deployment identity can be given
#   rights on it before GitHub Actions ever runs;
# - role assignments for the deployment identity (created in ../entra-id) and for the owner.
# Its own state is local (terraform.tfstate here, ignored by git); it holds no secrets.

data "azuread_client_config" "current" {}

data "azuread_service_principal" "github_deploy" {
  display_name = var.github_deploy_display_name
}

locals {
  # Global names must be unique; the subscription ID prefix keeps them stable and readable.
  suffix = substr(replace(var.subscription_id, "-", ""), 0, 6)

  # Roles the deployment identity may grant (ADR 0012): data roles of the app identities only.
  grantable_role_ids = [
    "ba92f5b4-2d11-453d-a403-e96b0029c9fe", # Storage Blob Data Contributor
    "2a2b9908-6ea1-4ae2-8e65-a410df84e7d1", # Storage Blob Data Reader
    "69a216fc-b8fb-44d8-bc22-1f3c2cd27a39", # Azure Service Bus Data Sender
    "4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0", # Azure Service Bus Data Receiver
    "3913510d-42f4-4e42-8a64-420c390055eb", # Monitoring Metrics Publisher
    "5e0bd9bd-7b93-4f28-af87-19fc36ad61bd", # Cognitive Services OpenAI User
  ]
  grantable_roles = join(", ", local.grantable_role_ids)
}

# --- Terraform state ------------------------------------------------------------------------

resource "azurerm_resource_group" "tfstate" {
  name     = "rg-docintel-tfstate"
  location = var.location
  tags     = { project = "docintel", purpose = "terraform-state" }
}

resource "azurerm_storage_account" "tfstate" {
  name                            = "stdocinteltf${local.suffix}"
  resource_group_name             = azurerm_resource_group.tfstate.name
  location                        = azurerm_resource_group.tfstate.location
  account_kind                    = "StorageV2"
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false # Entra ID only (backend use_azuread_auth)
  default_to_oauth_authentication = true

  blob_properties {
    versioning_enabled = true # earlier state versions can be restored
    delete_retention_policy {
      days = 30
    }
    container_delete_retention_policy {
      days = 30
    }
  }

  tags = azurerm_resource_group.tfstate.tags
}

resource "azurerm_storage_container" "tfstate" {
  name                  = "tfstate"
  storage_account_id    = azurerm_storage_account.tfstate.id
  container_access_type = "private"
}

# The owner runs Terraform locally too (first apply, break-glass).
resource "azurerm_role_assignment" "owner_tfstate" {
  scope                = azurerm_storage_container.tfstate.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = data.azuread_client_config.current.object_id
}

resource "azurerm_role_assignment" "deploy_tfstate" {
  scope                = azurerm_storage_container.tfstate.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = data.azuread_service_principal.github_deploy.object_id
  principal_type       = "ServicePrincipal"
}

# --- Environment resource group and the deployment identity's rights on it -----------------

resource "azurerm_resource_group" "environment" {
  name     = "rg-docintel-${var.environment}"
  location = var.location
  tags     = { project = "docintel", environment = var.environment }
}

resource "azurerm_role_assignment" "deploy_contributor" {
  scope                = azurerm_resource_group.environment.id
  role_definition_name = "Contributor"
  principal_id         = data.azuread_service_principal.github_deploy.object_id
  principal_type       = "ServicePrincipal"
}

# The owner calls the models from the local machine with the `az login` session (quality check of
# docs/plans/rag.md); Owner alone gives no data access. Not grantable in ../dev: the condition
# below allows service principals only.
resource "azurerm_role_assignment" "owner_openai" {
  scope                = azurerm_resource_group.environment.id
  role_definition_name = "Cognitive Services OpenAI User"
  principal_id         = data.azuread_client_config.current.object_id
}

# Terraform grants the app identities their data roles (ADR 0012). The condition limits the
# deployment identity to creating and deleting assignments of exactly those roles, for
# service principals only, so it cannot make itself or anyone else Owner.
resource "azurerm_role_assignment" "deploy_rbac_admin" {
  scope                = azurerm_resource_group.environment.id
  role_definition_name = "Role Based Access Control Administrator"
  principal_id         = data.azuread_service_principal.github_deploy.object_id
  principal_type       = "ServicePrincipal"
  description          = "Grant only the app identities' data roles (ADR 0012)."
  condition_version    = "2.0"
  condition            = <<-EOT
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
     )
     OR
     (
      @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.grantable_roles}}
      AND
      @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
     )
    )
    AND
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
     )
     OR
     (
      @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.grantable_roles}}
     )
    )
  EOT
}

# Long-running Static Web Apps operations (for example adding a custom domain) are polled at
# subscription scope (Microsoft.Web/locations/staticSitesOperationStatuses), outside the
# resource group. That operation type is not in the provider's published list, so the role
# allows reading Microsoft.Web location-level operation results (no resource data, no writes).
resource "azurerm_role_definition" "swa_operation_status_reader" {
  name        = "docintel Static Web Apps operation status reader"
  scope       = "/subscriptions/${var.subscription_id}"
  description = "Read the status of Static Web Apps operations (polled by Terraform)."

  permissions {
    actions = ["Microsoft.Web/locations/*/read"]
  }

  assignable_scopes = ["/subscriptions/${var.subscription_id}"]
}

resource "azurerm_role_assignment" "deploy_swa_operation_status" {
  scope              = "/subscriptions/${var.subscription_id}"
  role_definition_id = azurerm_role_definition.swa_operation_status_reader.role_definition_resource_id
  principal_id       = data.azuread_service_principal.github_deploy.object_id
  principal_type     = "ServicePrincipal"
}
