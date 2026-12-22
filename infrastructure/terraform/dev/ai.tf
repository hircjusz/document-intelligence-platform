# --- Azure OpenAI (ADR 0017, docs/plans/rag.md): pay per token, no charge while idle ---------------

resource "azurerm_cognitive_account" "openai" {
  name                = "oai-${local.name}-${local.suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  kind                = "OpenAI"
  sku_name            = var.openai_sku
  # Entra tokens only, no account keys (ADR 0012); they need a custom subdomain.
  custom_subdomain_name = "oai-${local.name}-${local.suffix}"
  local_auth_enabled    = false
  tags                  = local.tags
}

resource "azurerm_cognitive_deployment" "embeddings" {
  # The apps pass the deployment name as the model.
  name                 = var.embedding_model
  cognitive_account_id = azurerm_cognitive_account.openai.id
  # Vectors of different models cannot be compared, so the model never changes by itself.
  version_upgrade_option = "NoAutoUpgrade"

  model {
    format  = "OpenAI"
    name    = var.embedding_model
    version = var.embedding_model_version
  }

  sku {
    name     = var.embedding_deployment_type
    capacity = var.embedding_capacity
  }
}

resource "azurerm_cognitive_deployment" "answers" {
  name                   = var.answer_model
  cognitive_account_id   = azurerm_cognitive_account.openai.id
  version_upgrade_option = "NoAutoUpgrade"

  model {
    format  = "OpenAI"
    name    = var.answer_model
    version = var.answer_model_version
  }

  sku {
    name     = var.answer_deployment_type
    capacity = var.answer_capacity
  }

  # The account accepts one deployment change at a time.
  depends_on = [azurerm_cognitive_deployment.embeddings]
}
