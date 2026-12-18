terraform {
  required_version = ">= 1.9"

  required_providers {
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.10"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.7"
    }
  }
}

# The tenant is pinned, so the local `az` default never decides where the registrations go
# (docs/deploy/README.md). Sign in with `az login --tenant <tenant_id>` as the owner.
provider "azuread" {
  tenant_id = var.tenant_id
}
