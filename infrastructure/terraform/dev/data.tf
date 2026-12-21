# --- Blob Storage: original files ---------------------------------------------------------------

resource "azurerm_storage_account" "this" {
  name                            = "stdocintel${var.environment}${local.suffix}"
  resource_group_name             = data.azurerm_resource_group.this.name
  location                        = local.location
  account_kind                    = "StorageV2"
  account_tier                    = "Standard"
  account_replication_type        = var.storage_replication_type
  access_tier                     = "Hot"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false # Entra ID only: no account keys anywhere (ADR 0012)
  default_to_oauth_authentication = true

  blob_properties {
    delete_retention_policy {
      days = 7
    }
    container_delete_retention_policy {
      days = 7
    }
  }

  tags = local.tags
}

resource "azurerm_storage_container" "documents" {
  name                  = local.container_name
  storage_account_id    = azurerm_storage_account.this.id
  container_access_type = "private"
}

# --- Service Bus Basic: processing queue (ADR 0010) ---------------------------------------------

resource "azurerm_servicebus_namespace" "this" {
  name                = "sb-${local.name}-${local.suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = local.location
  sku                 = var.servicebus_sku
  minimum_tls_version = "1.2"
  local_auth_enabled  = false # no SAS keys: Entra ID only (ADR 0012)
  tags                = local.tags
}

# Same settings as the emulator queue (infrastructure/docker/servicebus-emulator/Config.json),
# except the message TTL, which the emulator caps at one hour.
resource "azurerm_servicebus_queue" "processing" {
  name                                 = local.queue_name
  namespace_id                         = azurerm_servicebus_namespace.this.id
  lock_duration                        = "PT5M"
  max_delivery_count                   = 5 # keep >= Messaging:Consumer:MaxAttempts
  default_message_ttl                  = "P14D"
  dead_lettering_on_message_expiration = true
  requires_duplicate_detection         = false
  requires_session                     = false
  partitioning_enabled                 = false
}

# --- Azure SQL Database: Entra-only server, free offer database (ADR 0003, ADR 0012) -------------

resource "azurerm_mssql_server" "this" {
  name                          = "sql-${local.name}-${local.suffix}"
  resource_group_name           = data.azurerm_resource_group.this.name
  location                      = local.location
  version                       = "12.0"
  minimum_tls_version           = "1.2"
  public_network_access_enabled = true

  azuread_administrator {
    login_username              = var.sql_admin_group_name
    object_id                   = var.sql_admin_group_object_id
    tenant_id                   = data.azurerm_client_config.current.tenant_id
    azuread_authentication_only = true # no SQL logins or passwords
  }

  tags = local.tags
}

# Container Apps on the Consumption profile have no fixed outbound IPs; this rule admits
# Azure services only (not the internet). Access still needs an Entra token and a database user.
resource "azurerm_mssql_firewall_rule" "azure_services" {
  name             = "AllowAllWindowsAzureIps"
  server_id        = azurerm_mssql_server.this.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

resource "azurerm_mssql_firewall_rule" "clients" {
  for_each = var.sql_client_ip_ranges

  name             = each.key
  server_id        = azurerm_mssql_server.this.id
  start_ip_address = each.value[0]
  end_ip_address   = each.value[1]
}

# azurerm has no arguments for the free offer, so the database is created through the ARM API
# (Microsoft Learn: "Build and test apps with the Azure SQL Database free tier", Terraform tab).
resource "azapi_resource" "database" {
  type      = "Microsoft.Sql/servers/databases@2023-08-01"
  name      = local.database_name
  parent_id = azurerm_mssql_server.this.id
  location  = local.location

  body = {
    sku = {
      name     = "GP_S_Gen5"
      tier     = "GeneralPurpose"
      family   = "Gen5"
      capacity = 2
    }
    properties = {
      createMode                       = "Default"
      maxSizeBytes                     = 34359738368 # 32 GB, the free allowance
      requestedBackupStorageRedundancy = "Local"
      useFreeLimit                     = var.sql_use_free_limit
      freeLimitExhaustionBehavior      = var.sql_free_limit_exhaustion_behavior
    }
  }

  tags = local.tags
}
