# Non-secret IDs from `terraform output` in ../entra-id (docs/deploy/stage-1-azure.md).
api_client_id             = "f6149630-afc9-44be-a975-91ac19fd4eed"
sql_admin_group_name      = "docintel-sql-admins"
sql_admin_group_object_id = "89b1544e-34f6-42d1-a10e-d50b5f1d642c"

# Panel on the owner's domain: CNAME doc-intelligence -> the Static Web App's default host (DNS at hostido).
panel_custom_domain = "doc-intelligence.dariuszuchman.pl"

# User IDs allowed into the workspace: the userId from the API's 403 "No access to this workspace"
# (docs/deploy/entra-id.md).
allowed_users = [
  "00000000-0000-0000-4d78-4854ec87c156", # Darek (personal Microsoft account)
]
