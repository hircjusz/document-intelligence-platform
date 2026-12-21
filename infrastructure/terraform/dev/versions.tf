terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.81"
    }
    azapi = {
      source  = "Azure/azapi"
      version = "~> 2.0"
    }
  }

  # State in the storage account created by ../bootstrap, with Entra ID auth (no account key).
  backend "azurerm" {
    subscription_id      = "97584fee-0207-41e6-b614-a4692178600c"
    resource_group_name  = "rg-docintel-tfstate"
    storage_account_name = "stdocinteltf97584f"
    container_name       = "tfstate"
    key                  = "dev.tfstate"
    use_azuread_auth     = true
  }
}

# Subscription pinned: never the local `az` default (docs/deploy/README.md). Locally Terraform
# uses the `az login` session; in GitHub Actions the ARM_* variables set by the workflow (OIDC).
provider "azurerm" {
  subscription_id     = var.subscription_id
  storage_use_azuread = true
  # Resource providers are registered once by the owner; the deployment identity has no
  # subscription-level rights to register them.
  resource_provider_registrations = "none"
  features {}
}

provider "azapi" {
  subscription_id = var.subscription_id
}
