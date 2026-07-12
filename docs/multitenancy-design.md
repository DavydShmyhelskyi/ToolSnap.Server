# ToolSnap — Multi-Tenancy Design (shared deployment, multiple companies)

Date: 2026-07-12 · Baseline schema: post-normalization (see `db-normalization-audit.md`)
Requirement: one deployment serves multiple companies; a user belongs to exactly one
company and can only ever read or affect that company's data.

## 1. Isolation model comparison

| Criterion | A. Shared DB + `company_id` (row-level) | B. Schema-per-tenant | C. Database-per-tenant |
|---|---|---|---|
| Isolation strength | Logical (query filter + FKs); can be hardened later with PostgreSQL RLS | Physical-ish (namespace) | Strongest |
| Fit with EF Core migrations | One model, one migration chain — matches the existing auto-migrate-on-startup design | Migration fan-out per schema; `search_path` juggling in Npgsql; auto-migrate must loop tenants | Same fan-out, plus connection-string routing and provisioning |
| Onboarding a company | 1 INSERT | DDL per signup (create schema + run migrations) | Create database per signup |
| Cross-tenant admin/reporting | Trivial (drop the filter) | Painful (union over schemas) | Very painful |
| Cost at diploma/SMB scale (tens of tenants, small tables) | Lowest | Medium | Highest |
| Blast radius of a bug | One WHERE clause — mitigated by a single, central global filter | Low | Lowest |

**Decision: A — shared database with a `company_id` discriminator.** The schema is small
(19 tables), tenants are small companies, the codebase already funnels every read through
one `ApplicationDbContext`, and EF Core global query filters give a *single* enforcement
point (§4) instead of per-handler discipline. B/C would break the auto-migrate-on-startup
design and multiply operational cost with no requirement driving it. RLS remains available
as a defense-in-depth hardening step on the same layout (documented as follow-up).

## 2. Table classification

Guiding rule: a table is **tenant-scoped** if its rows are created or edited by company
users, or describe company assets/events. It stays **global** only if its values are
system vocabulary that application code depends on by title.

| Table | Tenant-scoped? | New unique key | Notes |
|---|---|---|---|
| **companies** (new) | — (tenant root) | UNIQUE(name) | id uuid, name, created_at |
| users | **yes** | email stays **globally** unique | Login is by email alone; per-company emails would require a company selector at login. *Product-owner call; default = global email.* |
| brands | **yes** | (company_id, title) | Company-curated catalog. Keeping it global would let one company's admin edit every company's catalog — violates the isolation requirement. Also keeps the per-company Gemini prompt consistent. |
| models | **yes** | (company_id, title) | Same reasoning; brand_id FK stays (same-company by construction — see §5 write isolation). |
| tool_types | **yes** | (company_id, title) | Companies have different tool vocabularies. |
| tool_statuses | **yes** | (company_id, title) | Same. |
| locations | **yes** | (company_id, name) | Company sites. |
| location_types | **yes** | (company_id, title) | Same. |
| tools, tool_photos | **yes** | — | Company assets. |
| photo_sessions, photos_for_detection, detected_tools | **yes** | — | Company events/observations. |
| tool_assignments, tool_liabilities, tool_transfers | **yes** | — | Company events. Open-liability partial UNIQUE stays on (tool_assignment_id) — assignment ids are globally unique, no widening needed. |
| roles | **no — global** | title stays globally unique | Titles `admin`/`user` are authorization anchors hard-wired in `[Authorize(Roles=...)]` and registration. Per-company copies would multiply invariants without user value. |
| action_types | **no — global** | global unique title | `take`/`return` are protocol constants of the mobile flow (`by-title` endpoint). |
| photo_types | **no — global** | global unique title | `front` etc. — used by `tool-photos/file?photoTypeTitle=`. |

⚠ **Product-owner flags** (defaults applied if not overruled):
1. Global tables (roles/action_types/photo_types) remain writable by any company admin —
   pre-existing exposure, now cross-tenant. Default: left as-is, recommended follow-up is a
   `superadmin` role gating those three controllers.
2. `users.email` globally unique (see above).
3. Registration semantics change: registrant becomes the **admin of a newly created
   company** (companyName optional → auto-generated from the email local part, so the
   current mobile client keeps working without changes).

## 3. Unique indexes to widen (from the normalization pass)

Widened to `(company_id, X)`: `ix_brands_title`, `ix_models_title`, `ix_tool_types_title`,
`ix_tool_statuses_title`, `ix_location_types_title`, `ix_locations_name`.
Unchanged (global tables / tenant-agnostic keys): `ix_roles_title`, `ix_action_types_title`,
`ix_photo_types_title`, `ix_users_email`, `ix_tool_liabilities_assignment_open`.
Hot-path partial indexes gain `company_id` as leading column (as flagged in the earlier
optimization pass): `ix_tool_assignments_tool_id_active`, `..._user_id_active`,
`ix_tool_liabilities_user_id_open`. (`..._due_reminder_pending` stays tenant-agnostic — the
DeadlineCheckerJob scans across tenants by design.)

## 4. Isolation enforcement

- **Marker**: `Domain.Models.ITenantOwned { Guid CompanyId }` implemented by all 15
  tenant-scoped entities. Plain `Guid` (not a strong-typed id record) so the context can
  apply filters/stamping generically; the `Company` aggregate itself keeps a `CompanyId`
  record id per repo convention.
- **Global query filter** (single enforcement point): `ApplicationDbContext.OnModelCreating`
  iterates every `ITenantOwned` entity type and applies
  `e => TenantIsolationDisabled || e.CompanyId == CurrentCompanyId`, where both members are
  context properties delegating to an injected `ICurrentTenant`. No handler can forget the
  filter; EF re-binds the filter to the live context instance per query.
- **Deny by default**: `ICurrentTenant.CompanyId` is `Guid.Empty` when the request carries
  no tenant (anonymous, or a pre-tenancy JWT) → the filter matches nothing.
- **Write stamping**: `SaveChangesAsync` override stamps `CompanyId` on every `Added`
  `ITenantOwned` entry that has none — create handlers need no changes and cannot forget.
  A caller can never choose a foreign company id: no DTO exposes `companyId`.
- **Write isolation for FK payloads**: a client sending another company's brand/tool/… id
  is stopped because every create/update handler validates referenced ids through queries,
  and those queries are tenant-filtered — the foreign id resolves to "not found" (404).
  DB-level composite FKs `(company_id, x_id)` are a documented hardening option, not needed
  for the requirement.
- **Explicit bypasses** (the complete list): `UsersQueries.GetByEmailAsync` and
  `GetByRefreshTokenAsync` (login/refresh must find the user *before* a tenant exists) and
  the `DeadlineCheckerJob` background scope (`ITenantControl.DisableIsolation()` — scans all
  tenants for due reminders). Every other query goes through the filter.

## 5. Tenant resolution & auth

- JWT gains a `company_id` claim, issued by `JwtTokenGenerator` from `users.company_id` at
  login/refresh/registration. `CurrentTenant` (scoped, Api layer, `IHttpContextAccessor`)
  parses it; absent/invalid → `Guid.Empty` (deny). Pre-tenancy tokens therefore stop
  working — users must log in again after the rollout (documented, acceptable).
- **Onboarding**: `POST /auth/register` creates a **Company** (name from `companyName`,
  auto-generated when omitted) and the registrant as its **admin**, in one transaction.
  Additional users are created by that admin via the existing `POST /users`
  (auto-stamped to the admin's company). Invite flows are follow-up.
- **Existing data**: a seed company `"Default Company"` with fixed id
  `11111111-1111-1111-1111-111111111111` is inserted by the migration and every existing
  row is backfilled to it (column added with that default value → zero data loss).
- **Admin panel**: no code change required — the panel operates on whatever the token can
  see, so a company admin now sees exactly their company. A cross-company "super admin"
  console is a flagged follow-up, out of scope here.

## 6. Consequential details

- Gemini detection prompt cache key becomes `gemini:detection-prompt:{companyId}` — the
  catalog behind it is now per-company (the prompt builder's queries are tenant-filtered
  automatically).
- `GET action-types/by-title/{take|return}` keeps working for every tenant (global table).
- Multi-device/multi-session limits, RLS hardening, superadmin role, invites: follow-ups.

## 7. As-built notes & verification (2026-07-12)

Implemented exactly as proposed, with one deviation: **Company uses a plain `Guid` key**
(not a `CompanyId` record) because EF Core rejects a plain-Guid FK targeting a
converter-typed PK; this keeps the generic `ITenantOwned` FK wiring type-safe.

Migration `20260712195655_AddCompanyMultiTenancy` applied to the live DB with zero data
loss (identical row counts before/after; every pre-existing row in the seed company).

**Isolation proof** (`tests/ToolSnap.IntegrationTests/TenantIsolationTests.cs` + live HTTP
E2E with two registered companies):
- Company B cannot list, resolve by primary key, or update Company A's rows —
  query-layer (`Option.None`), handler-layer (`NotFoundException`) and HTTP-layer (404),
  and A's data is verifiably untouched after the attempt.
- `B GET /users` does not reveal A's users.
- The same brand title exists in both companies (201 + 201); a second same-title row
  within one company is rejected by the composite unique index (SQLSTATE 23505 → 409).
- SaveChanges auto-stamping verified: rows created under tenant A carry A's company id.

**Client impact**: `POST /auth/register` now creates a company (optional `companyName`,
derived from email when absent — the current mobile client keeps working) and the
registrant gets the `admin` role; `AuthenticationResponseDto` gains `companyId`
(appended, additive). Pre-tenancy JWTs see no data until the user logs in again.
Admin panel needed no changes — it now shows exactly the caller's company.
