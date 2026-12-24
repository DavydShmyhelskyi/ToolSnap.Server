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
| Decisions and their reasons | `docs/adr/` |
| Update, rollback, incident | `docs/runbook.md`, `docs/templates/postmortem.md` |
| Tests | `docs/testing.md` |
| Rules for changes | `CLAUDE.md`, `AI_RULES.md`, `CONTRIBUTING_AI.md`, `CONTRIBUTING.md` |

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

### Adding a New Entity

Use `Brand` as the sample dictionary and `WorkShift` as the sample with rules.

1. **Domain:** `src/Domain/Models/{Group}/{Entity}.cs` and `{Entity}Id.cs`. A company's own data implements `ITenantOwned`.
2. **Application:** interfaces in `Common/Interfaces/Repositories` and `Common/Interfaces/Queries`; commands with handlers and validators in
   `Entities/{Entities}/Commands`; refusals in `Entities/{Entities}/Exceptions`.
3. **Infrastructure:** `Persistence/Configurations`, `Repositories`, `Queries`; register them in
   `ConfigurePersistenceServices.AddRepositories()`.
4. **Api:** DTO in `DTOs`, DTO validator in `Modules/Validators`, error factory in `Modules/Errors`, controller. Dictionaries also have a
   controller service (`Services/Abstract`, `Services/Implementation`), registered in `SetupModule.AddControllerServices()`.
5. **Rights:** a policy on every action and a line in `RouteAccess.tsv`.
6. **Migration:** the command is in `CLAUDE.md`. Add grants if a worker reads the table.
7. **Phones:** add it to the sync snapshot if the app needs it offline.
8. **Tests and documentation:** rights, tenant isolation, main refusals; `docs/er-diagram.md`, `docs/api.md`, `docs/site/`.
