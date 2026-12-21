variable "tenant_id" {
  description = "Entra ID tenant (directory) of Subscription 1, the owner's personal account. Find it with: az account show --subscription 97584fee-0207-41e6-b614-a4692178600c --query tenantId -o tsv"
  type        = string

  validation {
    condition     = can(regex("^[0-9a-fA-F-]{36}$", var.tenant_id))
    error_message = "tenant_id must be a tenant GUID."
  }
}

variable "name_prefix" {
  description = "Prefix of the app registrations' display names."
  type        = string
  default     = "docintel"
}

variable "sign_in_audience" {
  description = "Account types that can sign in (ADR 0006: work/school and personal Microsoft accounts)."
  type        = string
  default     = "AzureADandPersonalMicrosoftAccount"
}

variable "spa_redirect_uris" {
  description = "Panel redirect URIs: the local Vite dev server and, once it exists, the Static Web Apps host (https://<name>.azurestaticapps.net/)."
  type        = list(string)
  default     = ["http://localhost:5173/", "https://proud-tree-03da97e0f.5.azurestaticapps.net/", "https://doc-intelligence.dariuszuchman.pl/"]
}

variable "github_repository" {
  description = "GitHub repository (owner/name) whose `dev` environment may deploy to Azure."
  type        = string
  default     = "hircjusz/document-intelligence-platform"
}

variable "github_oidc_subject_repository" {
  description = "Repository part of the GitHub OIDC subject claim. GitHub issues subjects with immutable owner and repository IDs (repo:<owner>@<owner id>/<repo>@<repo id>); copy it from the 'subject claim' line that azure/login prints."
  type        = string
  default     = "repo:hircjusz@8265924/document-intelligence-platform@1500592192"
}
