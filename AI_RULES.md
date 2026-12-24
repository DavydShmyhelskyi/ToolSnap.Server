# AI_RULES.md: technical rules of the server

Derived from the code. If a rule and the code disagree, trust the code and fix the rule in the same pull request.

## Layers

| Project | References | Holds |
|---|---|---|
| `src/Domain` | nothing | entities, typed ids, invariants |
| `src/Application` | Domain | commands, validators, exceptions, interfaces, settings, error catalogue |
| `src/Infrastructure` | Application, Domain | EF Core, repositories, queries, files, e-mail, tokens |
| `src/Detection` | Infrastructure | Gemini calls and processing of detection jobs |
| `src/Api` | Domain, Infrastructure, Detection | controllers, DTOs, filters, rights |
| `src/Workers/*` | Infrastructure, Detection | detection and notification workers |

- Rules that must always hold belong to the entity; a workflow belongs to the command handler; reading belongs to `*Queries`.
- A controller checks rights, sends a command or a query and maps the result with `Match()`. Twelve newer controllers (work edits, damage
  reports, contours, translations and others) use `ApplicationDbContext` directly, some of them also for writing. Do not extend this:
  put new rules and new writes into a command handler.
- Handlers work through interfaces from `Application/Common/Interfaces`, never through `ApplicationDbContext`.

## Commands

- A command returns `Either<XxxException, T>`. Expected refusals are exceptions declared in `Application/Entities/{Entity}/Exceptions`
  and returned as `Left`, not thrown.
- A command that checks state and then changes it implements `ICompanyOperation`: `CompanyOperationBehaviour` runs such commands one at a
  time per company, in one transaction, with fresh reads.
- For other changes of several records use `IApplicationDbContext.BeginTransactionAsync()`; do not use `TransactionScope`.
- Validation has two levels: DTO validators in `Api/Modules/Validators` (HTTP only) and command validators next to the command. A check
  that protects data goes to the command, because `/sync` skips the first level.
- A refusal text goes to `ErrorCatalog` and `docs/error-codes.json`; clients translate it by code.

## C#

- Asynchronous all the way: no `.Result`, `.Wait()` or `GetAwaiter().GetResult()`. Pass the `CancellationToken` you received.
- Constructor injection only; no service locator in business logic. No mutable static state.
- `Option<T>` for "may be absent" in queries, `Either` for refusals in commands.
- DTOs are records with `FromDomain()`. Never return an entity, a password hash or a refresh token.
- Names: `CreateXxxCommand`, `XxxQueries`, `IXxxRepository`, `XxxErrorFactory`, `XxxDto`, `XxxId`, private fields `_camelCase`.

## Database

- LINQ first. Raw SQL is allowed only where EF Core has no equivalent: locks, `FOR UPDATE SKIP LOCKED` queues, system functions. Always
  interpolated (`FromSql($"…")`, `ExecuteSqlAsync($"…")`), so values become parameters. No Dapper.
- Tables and columns become snake_case automatically: no `[Table]` or `[Column]`, configuration only in Fluent API.
- Avoid N+1; project the columns you need; materialise once, at the end; page long lists.
- `ExecuteUpdate` and `ExecuteDelete` bypass `SaveChanges` and therefore the phone sync journal. Do not use them on synchronised tables.
- Migrations are additive. Never edit or delete one that has been merged. A new required column needs a value for existing rows.
- The API applies migrations at start, so back up a working database first (`docs/runbook.md`).
- A table or column a worker reads must be granted in `deploy/db/grants.sql`.

## Security

- The company comes only from the token (`CurrentTenant`). Look up every id from a request through a filtered query.
- A new route needs a policy and a line in `tests/ToolSnap.IntegrationTests/Http/RouteAccess.tsv`; the test fails without it.
- Every upload goes through `ImageUploadAttribute` and `ImageFiles` (type by signature, 10 MB); the path comes from `StoredFile.New`.
- Passwords: BCrypt and `PasswordRules`. Do not change the algorithm.
- Do not log tokens, passwords, e-mails, phone numbers or photo contents. Log with templates: `"Created {Id}"`.
- CORS: in development any origin, otherwise only the configured panel addresses, with credentials. HTTPS metadata is required outside
  development. Keep the middleware order in `Program.cs`.

## Tests

- xUnit. Integration tests run the real API against PostgreSQL; no in-memory database and no mocked repositories.
- Domain rules get fast unit tests. After changing debt rules (`ToolLiability`, `ToolLiabilityClaim`) run mutation testing
  (`docs/testing.md`).
- Bug fix: first a test that reproduces the bug.
