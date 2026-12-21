output "state_resource_group_name" {
  description = "Resource group of the state storage account (backend resource_group_name)."
  value       = azurerm_resource_group.tfstate.name
}

output "state_storage_account_name" {
  description = "State storage account (backend storage_account_name)."
  value       = azurerm_storage_account.tfstate.name
}

output "state_container_name" {
  description = "State container (backend container_name)."
  value       = azurerm_storage_container.tfstate.name
}

output "environment_resource_group_name" {
  description = "Resource group the environment configuration deploys into."
  value       = azurerm_resource_group.environment.name
}
