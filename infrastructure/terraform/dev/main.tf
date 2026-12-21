# Stage 1 Azure environment (docs/plans/stage-1-mvp.md task 13, docs/deploy/stage-1-azure.md).
# The resource group is created by ../bootstrap, which also gives the deployment identity its rights.

data "azurerm_client_config" "current" {}

data "azurerm_resource_group" "this" {
  name = "rg-docintel-${var.environment}"
}

locals {
  location = data.azurerm_resource_group.this.location
  # Global names must be unique; the subscription ID prefix keeps them stable and readable.
  suffix = substr(replace(var.subscription_id, "-", ""), 0, 6)
  name   = "docintel-${var.environment}"
  tags = {
    project     = "docintel"
    environment = var.environment
    managed_by  = "terraform"
  }

  queue_name     = "document-processing"
  container_name = "documents"
  database_name  = "DocumentIntelligence"
}

# --- Monitoring (ADR 0014) ------------------------------------------------------------------

resource "azurerm_log_analytics_workspace" "this" {
  name                = "log-${local.name}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  sku                 = "PerGB2018"
  retention_in_days   = var.log_analytics_retention_days
  daily_quota_gb      = var.log_analytics_daily_quota_gb
  tags                = local.tags
}

resource "azurerm_application_insights" "this" {
  name                = "appi-${local.name}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  workspace_id        = azurerm_log_analytics_workspace.this.id
  application_type    = "web"
  # Entra auth only: the apps send with their managed identities (Monitoring Metrics Publisher),
  # so the connection string identifies the resource but cannot be used to send.
  local_authentication_enabled = false
  tags                         = local.tags
}
