# AI_CONTEXT.md — ToolSnap Backend API

Short orientation for AI assistants. The documents below describe the real code; when they disagree with it, trust the code.

| Question | Where |
|---|---|
| Processes, layers, request path | `docs/architecture.md` |
| Tables and relations | `docs/er-diagram.md` |
| Routes, rights, API conventions | `docs/api.md`, `tests/ToolSnap.IntegrationTests/Http/RouteAccess.tsv` |
| Main flows | `docs/scenarios.md` |
| Phone synchronisation | `docs/offline.md` |
| Tenant isolation | `docs/multitenancy-design.md` |
| Keys, sign-in, limits, hosting | `docs/security.md` |
| Workers and queues | `docs/services.md` |
| Presentation mode | `docs/showcase.md` |
| Rules for changes | `CLAUDE.md`, `AI_RULES.md`, `CONTRIBUTING_AI.md` |

## Things that are easy to break

- **Tenant.** The company comes only from the token (`CurrentTenant`). Global query filters live in `ApplicationDbContext`; every id
  from a request body must be looked up through a filtered query: a foreign key does not reject another company's record.
- **`/sync` calls commands directly**, so controller attributes, MVC filters and DTO validators do not apply there. One bad action is
  rejected alone; the batch never gets 400.
- **Sync journal** is written by `SaveChanges`. `ExecuteUpdate`/`ExecuteDelete` on synchronised tables would hide the change from phones.
- **State-changing commands** implement `ICompanyOperation`: one at a time per company, fresh reads after the lock.
- **Workers** connect with their own database roles: a new table or column they read must be added to `deploy/db/grants.sql`.
- **Encrypted columns** (e-mail, phone, push id) cannot be searched in SQL: use the lookup columns.
- **Refusal texts** must be in `ErrorCatalog` and `docs/error-codes.json`; clients translate them by code.
- **Tests without `TOOLSNAP_TEST_CONNECTION`** use the server from User Secrets. Give them their own PostgreSQL.

## Recipes

### Adding a New Entity (Complete Workflow)

Follow this sequence exactly — all existing entities follow it:

1. **Domain** — `src/Domain/Models/{EntityGroup}/{Entity}.cs` + `{Entity}Id.cs`
2. **Domain exceptions** — `src/Domain/Models/{EntityGroup}/{Entity}Exceptions.cs`
3. **Application interfaces** — `src/Application/Common/Interfaces/Repositories/I{Entity}Repository.cs` + `Queries/I{Entity}Queries.cs`
4. **Application commands** — `src/Application/Entities/{Entity}/Commands/Create{Entity}Command.cs` (+ handler + validator), repeat for Update/Delete
5. **Infrastructure** — `src/Infrastructure/Persistence/Configurations/{Entity}Configurations.cs`
6. **Infrastructure** — `src/Infrastructure/Persistence/Repositories/{Entity}Repository.cs` + `Queries/{Entity}Queries.cs`
7. **Infrastructure** — Register in `ConfigurePersistenceServices.cs` → `AddRepositories()`
8. **Api** — `src/Api/DTOs/{Entity}Dto.cs`
9. **Api** — `src/Api/Modules/Validators/{Entity}Validators.cs`
10. **Api** — `src/Api/Modules/Errors/{Entity}ErrorFactory.cs`
11. **Api** — `src/Api/Controllers/{Entity}Controller.cs`
12. **Api** — Register controller service in `SetupModule.cs`
13. **Database** — Add new EF Core migration: `dotnet ef migrations add Add{Entity} --project Infrastructure --startup-project Api`

### Where Business Logic Belongs

| Type | Location |
|------|----------|
| Domain rules (invariants) | Entity methods in `Domain/Models/` |
| Orchestration logic | Command handlers in `Application/Entities/*/Commands/` |
| Cross-entity orchestration | Command handler + `IApplicationDbContext.BeginTransactionAsync()` |
| Query logic | Query classes in `Infrastructure/Persistence/Queries/` |
| HTTP mapping | Controllers in `Api/Controllers/` |
| DTO construction | `XxxDto.FromDomain()` static methods |

**Never put business logic in controllers.** Controllers only: call mediator → map result.
