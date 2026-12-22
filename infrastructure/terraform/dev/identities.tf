# One user-assigned managed identity per container app, with data roles at the narrowest scope
# (ADR 0012). Created before the apps, so the first revision already has its rights.
# Database users and roles for these identities are created by the migration step (task 14).

resource "azurerm_user_assigned_identity" "api" {
  name                = "id-docintel-api"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  tags                = local.tags
}

resource "azurerm_user_assigned_identity" "worker_ocr" {
  name                = "id-docintel-worker-ocr"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  tags                = local.tags
}

locals {
  role_assignments = {
    api_blob = {
      scope     = azurerm_storage_container.documents.id
      role      = "Storage Blob Data Contributor"
      principal = azurerm_user_assigned_identity.api.principal_id
    }
    api_queue = {
      scope     = azurerm_servicebus_queue.processing.id
      role      = "Azure Service Bus Data Sender"
      principal = azurerm_user_assigned_identity.api.principal_id
    }
    api_telemetry = {
      scope     = azurerm_application_insights.this.id
      role      = "Monitoring Metrics Publisher"
      principal = azurerm_user_assigned_identity.api.principal_id
    }
    worker_ocr_blob = {
      scope     = azurerm_storage_container.documents.id
      role      = "Storage Blob Data Reader"
      principal = azurerm_user_assigned_identity.worker_ocr.principal_id
    }
    # Also used by the KEDA scale rule: no Data Owner role (ADR 0012).
    worker_ocr_queue = {
      scope     = azurerm_servicebus_queue.processing.id
      role      = "Azure Service Bus Data Receiver"
      principal = azurerm_user_assigned_identity.worker_ocr.principal_id
    }
    worker_ocr_telemetry = {
      scope     = azurerm_application_insights.this.id
      role      = "Monitoring Metrics Publisher"
      principal = azurerm_user_assigned_identity.worker_ocr.principal_id
    }
    # Embeddings (ADR 0017): the API embeds search queries, the worker embeds pages.
    api_openai = {
      scope     = azurerm_cognitive_account.openai.id
      role      = "Cognitive Services OpenAI User"
      principal = azurerm_user_assigned_identity.api.principal_id
    }
    worker_ocr_openai = {
      scope     = azurerm_cognitive_account.openai.id
      role      = "Cognitive Services OpenAI User"
      principal = azurerm_user_assigned_identity.worker_ocr.principal_id
    }
  }
}

resource "azurerm_role_assignment" "apps" {
  for_each = local.role_assignments

  scope                = each.value.scope
  role_definition_name = each.value.role
  principal_id         = each.value.principal
  principal_type       = "ServicePrincipal"
}
