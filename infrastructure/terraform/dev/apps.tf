# --- Container Apps (ADR 0004): one Consumption-only environment, API and OCR worker -------------

resource "azurerm_container_app_environment" "this" {
  name                       = "cae-${local.name}"
  resource_group_name        = data.azurerm_resource_group.this.name
  location                   = local.location
  log_analytics_workspace_id = azurerm_log_analytics_workspace.this.id
  logs_destination           = "log-analytics"
  tags                       = local.tags

  # Azure creates new environments with workload profiles; the built-in Consumption profile
  # is billed per second like the old Consumption-only environment and scales to zero.
  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

locals {
  registry_secret_name = "ghcr-pull-token"
  use_registry         = nonsensitive(var.ghcr_pull_token != null)

  # Adapter settings (ADR 0012): endpoints plus the app's identity client ID, never a key.
  common_env = {
    Storage__Blob__ServiceUri                      = azurerm_storage_account.this.primary_blob_endpoint
    Storage__Blob__ContainerName                   = local.container_name
    Messaging__ServiceBus__FullyQualifiedNamespace = "${azurerm_servicebus_namespace.this.name}.servicebus.windows.net"
    Messaging__ServiceBus__QueueName               = local.queue_name
    Sql__Server                                    = azurerm_mssql_server.this.fully_qualified_domain_name
    Sql__Database                                  = local.database_name
    Embeddings__Endpoint                           = azurerm_cognitive_account.openai.endpoint
    Embeddings__Model                              = azurerm_cognitive_deployment.embeddings.name
    APPLICATIONINSIGHTS_CONNECTION_STRING          = azurerm_application_insights.this.connection_string
  }

  identity_env = {
    for app, identity in {
      api        = azurerm_user_assigned_identity.api
      worker_ocr = azurerm_user_assigned_identity.worker_ocr
      } : app => {
      Storage__Blob__ManagedIdentityClientId         = identity.client_id
      Messaging__ServiceBus__ManagedIdentityClientId = identity.client_id
      Sql__ManagedIdentityClientId                   = identity.client_id
      Embeddings__ManagedIdentityClientId            = identity.client_id
      AzureMonitor__ManagedIdentityClientId          = identity.client_id
    }
  }

  api_env = merge(local.common_env, local.identity_env.api, {
    AzureAd__ClientId                     = var.api_client_id
    Access__AllowedUsers                  = join(",", var.allowed_users)
    Answers__Model                        = azurerm_cognitive_deployment.answers.name
    Chat__Cosmos__Endpoint                = azurerm_cosmosdb_account.this.endpoint
    Chat__Cosmos__DatabaseName            = azurerm_cosmosdb_sql_database.this.name
    Chat__Cosmos__ContainerName           = azurerm_cosmosdb_sql_container.chats.name
    Chat__Cosmos__ManagedIdentityClientId = azurerm_user_assigned_identity.api.client_id
    Cors__AllowedOrigins__0               = "https://${azurerm_static_web_app.panel.default_host_name}"
    }, var.panel_custom_domain == null ? {} : {
    Cors__AllowedOrigins__1 = "https://${var.panel_custom_domain}"
  })

  worker_ocr_env = merge(local.common_env, local.identity_env.worker_ocr, {
    ASPNETCORE_HTTP_PORTS = "8080" # health probes (ADR 0014)
  })
}

resource "azurerm_container_app" "api" {
  name                         = "ca-docintel-api"
  resource_group_name          = data.azurerm_resource_group.this.name
  container_app_environment_id = azurerm_container_app_environment.this.id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"
  tags                         = local.tags

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.api.id]
  }

  dynamic "secret" {
    for_each = local.use_registry ? [1] : []
    content {
      name  = local.registry_secret_name
      value = var.ghcr_pull_token
    }
  }

  dynamic "registry" {
    for_each = local.use_registry ? [1] : []
    content {
      server               = "ghcr.io"
      username             = var.ghcr_username
      password_secret_name = local.registry_secret_name
    }
  }

  ingress {
    external_enabled = true
    target_port      = 8080
    transport        = "auto"
    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0 # scale to zero when idle (NFR-COST-1)
    max_replicas = var.api_max_replicas

    container {
      name   = "api"
      image  = var.api_image
      cpu    = var.api_cpu
      memory = var.api_memory

      dynamic "env" {
        for_each = local.api_env
        content {
          name  = env.key
          value = env.value
        }
      }

      # Health probes (ADR 0014): /health/live runs no checks; /health/ready checks the
      # database and Blob (worker: also the queue consumer), so a replica gets traffic
      # only once a paused free database has resumed.
      liveness_probe {
        transport        = "HTTP"
        port             = 8080
        path             = "/health/live"
        interval_seconds = 30
      }

      readiness_probe {
        transport               = "HTTP"
        port                    = 8080
        path                    = "/health/ready"
        interval_seconds        = 30
        timeout                 = 10
        failure_count_threshold = 10
      }
    }
  }

  lifecycle {
    # The deployment workflow (task 14) rolls out images by SHA tag.
    ignore_changes = [template[0].container[0].image]
  }

  depends_on = [azurerm_role_assignment.apps]
}

resource "azurerm_container_app" "worker_ocr" {
  name                         = "ca-docintel-worker-ocr"
  resource_group_name          = data.azurerm_resource_group.this.name
  container_app_environment_id = azurerm_container_app_environment.this.id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"
  tags                         = local.tags

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.worker_ocr.id]
  }

  dynamic "secret" {
    for_each = local.use_registry ? [1] : []
    content {
      name  = local.registry_secret_name
      value = var.ghcr_pull_token
    }
  }

  dynamic "registry" {
    for_each = local.use_registry ? [1] : []
    content {
      server               = "ghcr.io"
      username             = var.ghcr_username
      password_secret_name = local.registry_secret_name
    }
  }

  # No ingress: the worker only pulls from the queue.
  template {
    min_replicas = 0
    max_replicas = var.worker_ocr_max_replicas

    container {
      name   = "worker-ocr"
      image  = var.worker_ocr_image
      cpu    = var.worker_ocr_cpu
      memory = var.worker_ocr_memory

      dynamic "env" {
        for_each = local.worker_ocr_env
        content {
          name  = env.key
          value = env.value
        }
      }

      # Health probes (ADR 0014): /health/live runs no checks; /health/ready checks the
      # database and Blob (worker: also the queue consumer), so a replica gets traffic
      # only once a paused free database has resumed.
      liveness_probe {
        transport        = "HTTP"
        port             = 8080
        path             = "/health/live"
        interval_seconds = 30
      }

      readiness_probe {
        transport               = "HTTP"
        port                    = 8080
        path                    = "/health/ready"
        interval_seconds        = 30
        timeout                 = 10
        failure_count_threshold = 10
      }
    }

    # KEDA scales on queue length, authenticated with the worker identity (ADR 0012).
    custom_scale_rule {
      name             = "processing-queue"
      custom_rule_type = "azure-servicebus"
      identity_id      = azurerm_user_assigned_identity.worker_ocr.id
      metadata = {
        namespace    = azurerm_servicebus_namespace.this.name
        queueName    = local.queue_name
        messageCount = tostring(var.worker_ocr_messages_per_replica)
      }
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }

  depends_on = [azurerm_role_assignment.apps]
}

# --- Static Web Apps Free: the panel (ADR 0005) ---------------------------------------------------

resource "azurerm_static_web_app" "panel" {
  name                = "stapp-${local.name}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.static_web_app_location
  sku_tier            = "Free"
  sku_size            = "Free"
  tags                = local.tags

  lifecycle {
    # Set by the static-web-apps-deploy action on every upload.
    ignore_changes = [repository_url, repository_branch]
  }
}

# Custom domain of the panel, validated through the CNAME record; Static Web Apps issues and
# renews the TLS certificate for free.
resource "azurerm_static_web_app_custom_domain" "panel" {
  count = var.panel_custom_domain == null ? 0 : 1

  static_web_app_id = azurerm_static_web_app.panel.id
  domain_name       = var.panel_custom_domain
  validation_type   = "cname-delegation"

  lifecycle {
    # Not returned by the API, so an imported or refreshed domain would otherwise be replaced.
    ignore_changes = [validation_type]
  }
}

# The first apply created the domain in Azure but failed while polling the operation (the
# deployment identity then lacked a subscription-scope read, now granted in ../bootstrap).
import {
  to = azurerm_static_web_app_custom_domain.panel[0]
  id = "/subscriptions/97584fee-0207-41e6-b614-a4692178600c/resourceGroups/rg-docintel-dev/providers/Microsoft.Web/staticSites/stapp-docintel-dev/customDomains/doc-intelligence.dariuszuchman.pl"
}
