# tests

| Folder | Purpose |
|---|---|
| `UnitTests/` | Domain and application logic, no I/O |
| `IntegrationTests/` | API and adapters against Docker Compose services (PostgreSQL, Azurite, Service Bus emulator) |
| `ArchitectureTests/` | Enforce layer boundaries (Domain references nothing; Api/workers do not reference engine-specific code) |

Test projects are created alongside the first code they cover.
