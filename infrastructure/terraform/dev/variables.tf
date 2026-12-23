# Cheapest sufficient SKUs as defaults (ADR 0007, NFR-COST-3). Non-secret IDs are set in
# terraform.tfvars; the only secret, the GHCR pull token, comes from TF_VAR_ghcr_pull_token.

variable "subscription_id" {
  description = "Subscription 1, the only subscription of this project (docs/deploy/README.md)."
  type        = string
  default     = "97584fee-0207-41e6-b614-a4692178600c"
}

variable "environment" {
  description = "Environment name; the resource group rg-docintel-<environment> is created by ../bootstrap."
  type        = string
  default     = "dev"
}

variable "static_web_app_location" {
  description = "Region of the Static Web App metadata (offered only in a few regions; West Europe refused new customers in December 2026). Content is served from the global edge either way."
  type        = string
  default     = "eastus2"
}

# --- Identities and access (outputs of ../entra-id) ------------------------------------------

variable "api_client_id" {
  description = "Client ID of the API app registration (entra-id output api_client_id): token audience."
  type        = string
}

variable "sql_admin_group_name" {
  description = "Entra group that administers the SQL server (entra-id output sql_admin_group_name)."
  type        = string
}

variable "sql_admin_group_object_id" {
  description = "Object ID of that group (entra-id output sql_admin_group_object_id)."
  type        = string
}

variable "allowed_users" {
  description = "User IDs (oid) allowed into the workspace (Access__AllowedUsers, docs/deploy/entra-id.md)."
  type        = list(string)
  default     = []
}

variable "sql_client_ip_ranges" {
  description = "Extra client IPv4 ranges allowed through the SQL firewall, name => [start, end]. Empty by default."
  type        = map(tuple([string, string]))
  default     = {}
}

variable "panel_custom_domain" {
  description = "Custom host name of the panel (a CNAME to the Static Web App's default host must exist before apply). Null: only the default host."
  type        = string
  default     = null
}

# --- Container images and registry -------------------------------------------------------------

variable "api_image" {
  description = "Image of the first API revision. Later revisions are set by the deployment workflow (task 14), which Terraform ignores."
  type        = string
  default     = "mcr.microsoft.com/dotnet/samples:aspnetapp"
}

variable "worker_ocr_image" {
  description = "Image of the first OCR worker revision; afterwards owned by the deployment workflow, like api_image."
  type        = string
  default     = "mcr.microsoft.com/dotnet/samples:aspnetapp"
}

variable "ghcr_username" {
  description = "GitHub user that owns the GHCR pull token."
  type        = string
  default     = "hircjusz"
}

variable "ghcr_pull_token" {
  description = "GHCR token with read:packages, stored as a Container Apps secret (ADR 0009, ADR 0012). Null: no registry is configured."
  type        = string
  default     = null
  sensitive   = true
}

# --- SKUs and sizes --------------------------------------------------------------------------------

variable "storage_replication_type" {
  description = "Storage account replication."
  type        = string
  default     = "LRS"
}

variable "servicebus_sku" {
  description = "Service Bus tier (ADR 0010: Basic, queues only)."
  type        = string
  default     = "Basic"
}

variable "sql_use_free_limit" {
  description = "Use the Azure SQL Database free offer (100,000 vCore seconds and 32 GB a month)."
  type        = bool
  default     = true
}

variable "sql_free_limit_exhaustion_behavior" {
  description = "AutoPause (no charges, offline until next month) or BillOverUsage (cannot be switched back)."
  type        = string
  default     = "AutoPause"

  validation {
    condition     = contains(["AutoPause", "BillOverUsage"], var.sql_free_limit_exhaustion_behavior)
    error_message = "Must be AutoPause or BillOverUsage."
  }
}

variable "log_analytics_retention_days" {
  description = "Log Analytics retention (30 days is included in the price)."
  type        = number
  default     = 30
}

variable "log_analytics_daily_quota_gb" {
  description = "Daily ingestion cap for Log Analytics, keeps a runaway log loop cheap (-1: none)."
  type        = number
  default     = 0.5
}

variable "openai_sku" {
  description = "Azure OpenAI account tier (S0 is the pay-per-token tier)."
  type        = string
  default     = "S0"
}

variable "embedding_model" {
  description = "Embedding model and deployment name (ADR 0017). Changing it means embedding every page again."
  type        = string
  default     = "text-embedding-3-small"
}

variable "embedding_model_version" {
  description = "Version of the embedding model."
  type        = string
  default     = "1"
}

variable "embedding_deployment_type" {
  description = "DataZoneStandard processes text only in the EU; GlobalStandard may process it anywhere (ADR 0017)."
  type        = string
  default     = "DataZoneStandard"
}

variable "embedding_capacity" {
  description = "Rate limit in thousands of tokens per minute; also bounds what a runaway loop can cost."
  type        = number
  default     = 100
}

variable "answer_model" {
  description = "Chat model that answers questions, and its deployment name (ADR 0018)."
  type        = string
  default     = "gpt-6-luna"
}

variable "answer_model_version" {
  description = "Version of the chat model."
  type        = string
  default     = "2026-09-22"
}

variable "answer_deployment_type" {
  description = "DataZoneStandard processes text only in the EU; GlobalStandard may process it anywhere (ADR 0018)."
  type        = string
  default     = "DataZoneStandard"
}

variable "answer_capacity" {
  description = "Rate limit in thousands of tokens per minute; also bounds what a runaway loop can cost."
  type        = number
  default     = 30
}

variable "cosmos_free_tier" {
  description = "Use the Azure Cosmos DB free tier (one account per subscription, fixed when the account is created)."
  type        = bool
  default     = true
}

variable "cosmos_throughput" {
  description = "Request units per second of the chat database and limit of the whole account; the free tier covers 1000."
  type        = number
  default     = 1000
}

variable "chat_retention_days" {
  description = "Days after its last question until a chat is deleted (the panel and the API say 30)."
  type        = number
  default     = 30
}

variable "api_cpu" {
  description = "vCPU of an API replica."
  type        = number
  default     = 0.5
}

variable "api_memory" {
  description = "Memory of an API replica (must match the CPU per Container Apps rules)."
  type        = string
  default     = "1Gi"
}

variable "api_max_replicas" {
  description = "Upper bound of API replicas."
  type        = number
  default     = 2
}

variable "worker_ocr_cpu" {
  description = "vCPU of an OCR worker replica (Tesseract is CPU bound)."
  type        = number
  default     = 1
}

variable "worker_ocr_memory" {
  description = "Memory of an OCR worker replica."
  type        = string
  default     = "2Gi"
}

variable "worker_ocr_max_replicas" {
  description = "Upper bound of OCR worker replicas."
  type        = number
  default     = 2
}

variable "worker_ocr_messages_per_replica" {
  description = "Queue messages per worker replica for the KEDA scale rule (the worker handles one at a time)."
  type        = number
  default     = 5
}
