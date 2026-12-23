# Architecture Decision Records

One file per decision, numbered: `NNNN-short-title.md`. Sections: Status, Date, Context, Decision, Alternatives considered, Consequences. Never edit an accepted ADR's decision; supersede it with a new one.

Status values: Proposed, Accepted, Superseded by NNNN, Deprecated.

| ADR | Title | Status |
|---|---|---|
| [0001](0001-standalone-platform-with-public-api.md) | Standalone platform behind a public API | Accepted |
| [0002](0002-dotnet-modular-monolith.md) | C# / .NET 10 only, modular monolith with two deployables | Accepted |
| [0003](0003-azure-sql-database-as-primary-store.md) | Azure SQL Database (free tier) as the primary store | Accepted |
| [0004](0004-azure-container-apps-hosting.md) | Host the API and workers on Azure Container Apps from Stage 1 | Accepted (configuration bullet superseded by 0012) |
| [0005](0005-react-spa-on-static-web-apps-free.md) | React + TypeScript + Tailwind admin panel on Static Web Apps (Free) | Accepted |
| [0006](0006-entra-id-msal-bearer-tokens.md) | Sign-in with Entra ID (MSAL), bearer tokens straight to the API | Accepted |
| [0007](0007-cheapest-sufficient-azure-sku.md) | Always pick the cheapest Azure service or SKU that is still sufficient | Accepted |
| [0008](0008-ocr-engine-behind-an-interface.md) | OCR engine behind an interface: Tesseract first, Document Intelligence second | Accepted |
| [0009](0009-container-registry-ghcr.md) | Container registry: GHCR; ACR only in a lab | Accepted |
| [0010](0010-service-bus-basic-queue-in-stage-1.md) | Service Bus Basic as the message broker (queues only) | Accepted |
| [0011](0011-github-actions-oidc-to-azure.md) | Deploy to Azure from GitHub Actions with OIDC workload identity federation | Accepted |
| [0012](0012-managed-identity-from-stage-1.md) | Managed identity and RBAC for Azure resources from Stage 1 | Accepted |
| [0013](0013-ocr-and-pdf-tools-as-command-line-processes.md) | Tesseract and Poppler as command-line tools in the worker image | Accepted |
| [0014](0014-opentelemetry-distro-and-health-probes.md) | Microsoft OpenTelemetry Distro for Application Insights, and health probes | Accepted |
| [0015](0015-api-authentication-modes-and-allowlist.md) | API authentication: Entra ID in Azure, a Development scheme locally, allowlist in configuration | Accepted |
| [0016](0016-web-panel-client-and-configuration.md) | Web panel: generated API client, build-time configuration and a development sign-in mode | Accepted |
| [0017](0017-azure-openai-embeddings-in-azure-sql.md) | Azure OpenAI embeddings, stored in Azure SQL and searched exactly | Accepted |
| [0018](0018-chat-model-for-answers-with-sources.md) | Chat model for answers with sources | Accepted |
| [0019](0019-chat-agent-with-one-search-tool.md) | Chat agent with one search tool (Microsoft Agent Framework) | Accepted |
| [0020](0020-chats-in-cosmos-db.md) | Chats in Azure Cosmos DB (free tier) | Accepted |
