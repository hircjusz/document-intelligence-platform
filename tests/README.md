# tests

| Folder | Purpose |
|---|---|
| `UnitTests/` | Domain and application logic, no I/O (first tests arrive with the domain model, task 3) |
| `IntegrationTests/` | API and adapters against Docker Compose services (SQL Server, Azurite, Service Bus emulator) |
| `ArchitectureTests/` | Enforce layer boundaries (Domain references nothing; Api/workers do not reference engine-specific code) |

Each folder holds one project, `DocumentIntelligence.<Folder>`. Shared test settings (xUnit v3 on Microsoft.Testing.Platform) are in `tests/Directory.Build.props`.
