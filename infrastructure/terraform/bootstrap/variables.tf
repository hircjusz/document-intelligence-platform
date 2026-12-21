variable "subscription_id" {
  description = "Subscription 1, the only subscription of this project (docs/deploy/README.md)."
  type        = string
  default     = "97584fee-0207-41e6-b614-a4692178600c"
}

variable "tenant_id" {
  description = "Entra ID tenant of Subscription 1 (az account show --subscription <id> --query tenantId -o tsv)."
  type        = string
  default     = "9b520e8d-571e-438c-b3c3-e9fb9b3c5ae4"
}

variable "location" {
  description = "Region of the resource groups and the state storage account."
  type        = string
  default     = "polandcentral"
}

variable "environment" {
  description = "Environment whose resource group this configuration creates and delegates (rg-docintel-<environment>)."
  type        = string
  default     = "dev"
}

variable "github_deploy_display_name" {
  description = "Display name of the deployment identity created in ../entra-id."
  type        = string
  default     = "docintel-github-deploy"
}
