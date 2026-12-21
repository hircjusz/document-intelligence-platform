# Deploy

Azure setup, environments, runbooks and cost notes.

- [container-images.md](container-images.md): container images in GitHub Container Registry, tags and access.

## Azure subscription (mandatory)

This project uses **one subscription only**:

| | |
|---|---|
| Subscription | `Subscription 1` |
| Subscription ID | `97584fee-0207-41e6-b614-a4692178600c` |
| Account | the owner's personal Microsoft account |

The owner's machine is also signed in to other tenants and subscriptions (Legisratios). **Never create, change or read resources for this project in them.**

Before any `az` or Terraform command run locally:

```bash
az account show --query "{name:name, id:id, user:user.name}" -o table
# if it is not Subscription 1:
az account set --subscription 97584fee-0207-41e6-b614-a4692178600c
```

Nothing may depend on the local `az` default:

- Terraform pins `subscription_id` in the `azurerm` provider block (variable with this ID as the default) and the state backend.
- GitHub Actions passes this subscription ID to `azure/login` (OIDC, ADR 0011).
- Resource groups for this project are named `rg-docintel-*`.
- The Entra ID tenant is the directory of this subscription; the `azuread` provider pins `tenant_id` the same way.

## Runbooks

- [entra-id.md](entra-id.md): app registrations for the API and the panel, API auth settings, allowlist.
- [stage-1-azure.md](stage-1-azure.md): the Stage 1 Azure environment in Terraform: bootstrap, deployment identity (OIDC), create, change, tear down, costs.
