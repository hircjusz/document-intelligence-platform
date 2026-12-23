# --- Azure Cosmos DB for chats (ADR 0020): free tier, 1000 RU/s and 25 GB for nothing ------------

resource "azurerm_cosmosdb_account" "this" {
  name                = "cosmos-${local.name}-${local.suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  offer_type          = "Standard"
  kind                = "GlobalDocumentDB"
  # One account per subscription, chosen at creation; not offered for serverless accounts.
  free_tier_enabled = var.cosmos_free_tier
  # Entra tokens only, no account keys (ADR 0012).
  local_authentication_enabled = false
  minimal_tls_version          = "Tls12"
  tags                         = local.tags

  # Azure refuses throughput above the free allowance, so the account cannot cost anything by mistake.
  capacity {
    total_throughput_limit = var.cosmos_throughput
  }

  # A chat reads its own last write.
  consistency_policy {
    consistency_level = "Session"
  }

  geo_location {
    location          = local.location
    failover_priority = 0
  }
}

resource "azurerm_cosmosdb_sql_database" "this" {
  name                = "docintel"
  resource_group_name = data.azurerm_resource_group.this.name
  account_name        = azurerm_cosmosdb_account.this.name
  # Shared by the containers, so a later one also fits in the free allowance.
  throughput = var.cosmos_throughput
}

resource "azurerm_cosmosdb_sql_container" "chats" {
  name                  = "chats"
  resource_group_name   = data.azurerm_resource_group.this.name
  account_name          = azurerm_cosmosdb_account.this.name
  database_name         = azurerm_cosmosdb_sql_database.this.name
  partition_key_paths   = ["/userId"]
  partition_key_version = 2
  # Counted from the last question; chats can quote documents, so they are not kept for good.
  default_ttl = var.chat_retention_days * 24 * 60 * 60

  # Questions and answers are never searched; indexing them would only cost request units.
  indexing_policy {
    indexing_mode = "consistent"
    included_path {
      path = "/*"
    }
    excluded_path {
      path = "/turns/*"
    }
  }
}

# Data access is a role of Cosmos DB itself, not of Azure RBAC. Only the API reads and writes chats.
resource "azurerm_cosmosdb_sql_role_assignment" "api_chats" {
  resource_group_name = data.azurerm_resource_group.this.name
  account_name        = azurerm_cosmosdb_account.this.name
  role_definition_id  = "${azurerm_cosmosdb_account.this.id}/sqlRoleDefinitions/00000000-0000-0000-0000-000000000002" # Built-in Data Contributor
  principal_id        = azurerm_user_assigned_identity.api.principal_id
  scope               = "${azurerm_cosmosdb_account.this.id}/dbs/${azurerm_cosmosdb_sql_database.this.name}/colls/${azurerm_cosmosdb_sql_container.chats.name}"
}
