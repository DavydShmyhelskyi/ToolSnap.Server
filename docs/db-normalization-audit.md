# ToolSnap — Database Normalization Audit

Date: 2026-07-12 · Schema as of migration `20260712141831_AddHotPathPartialIndexes`
Scope: all 18 base tables in `ApplicationDbContextModelSnapshot.cs`.
Notation: `X → Y` = functional dependency (X determines Y); PK = primary key; CK = candidate key.

## Method

Every table uses a client-generated `uuid` surrogate PK. Consequences used throughout:

1. **1NF** holds if every column is atomic — verified for the whole schema: there are no
   arrays, JSON, or delimiter-packed columns. Latitude/longitude pairs are two scalar
   columns (atomic); file paths are *derived at runtime* (`GetFilePath()`), never stored.
2. **2NF** (no partial dependency on a *composite* key) is trivially satisfied by every
   table, because no table has a composite primary key. This includes the linking/event
   tables (`tool_assignments`, `tool_transfers`): they are event entities with their own
   surrogate identity, not composite-key junction tables.
3. The interesting questions are therefore **3NF** (transitive dependencies) and **BCNF**
   (every determinant is a candidate key), plus whether candidate keys that exist *in the
   business rules* are actually *enforced by the DBMS*. An unenforced candidate key is not
   an NF violation in the formal sense (normal forms classify dependency structure, not
   enforcement), but it voids the BCNF claim in practice the moment a duplicate slips in —
   so we treat "declared in code, unenforced in DB" as a defect to fix.

## Per-table analysis

### A. Reference tables — `roles`, `tool_types`, `brands`, `tool_statuses`, `action_types`, `photo_types`, `location_types`

Heading: `R(id, title)`.
- PK `{id}`. CK `{title}` — this is a real business key: every `Create*Command` handler
  rejects duplicates via `GetByTitleAsync`, and the domain factories normalize titles
  (`Trim().ToLower()`), so equality is well-defined.
- FDs: `id → title`; `title → id`.
- NF: 1NF ✓, 2NF ✓ (single-attribute key), 3NF ✓ (no non-key attribute pairs), BCNF ✓
  (both determinants are candidate keys).
- **Defect (not an NF violation): `{title}` is unenforced in the DBMS.** The app check is
  check-then-insert and racy; a duplicate title breaks by-title consumers:
  `GET /action-types/by-title/{title}` (used by the mobile take/return flow),
  `GET /tool-photos/file?photoTypeTitle=`, Gemini title→id matching, and the
  `roles`-by-title lookups in registration/authorization.
- **Verdict: normalize (enforce CK)** — add `UNIQUE` index on `title` per table.

### B. `models(id, title, brand_id?)`

- The audit item "models missing `brand_id`" was a genuine design defect and was already
  fixed by migration `20260712141219_AddBrandToModels`: Brand 1—N Model, optional
  participation (`brand_id` nullable: unbranded/generic models are legitimate, and legacy
  rows are NULL until backfilled), `ON DELETE SET NULL`, indexed. The correct relationship
  is exactly this — a model belongs to at most one brand.
- PK `{id}`. CK `{title}` — `CreateModelCommand` enforces **global** title uniqueness
  (across brands), matching how Gemini results and mobile pickers resolve models by bare
  title. FDs: `id → title, brand_id`; `title → id` (hence `title → brand_id`).
- NF: BCNF ✓ under the same reasoning as group A; same enforcement defect.
- **Verdict: normalize (enforce CK)** — `UNIQUE(title)`. If the business rule ever relaxes
  to per-brand uniqueness, replace with `UNIQUE(brand_id, title)`; today the global rule
  is what the application implements.

### C. `locations(id, name, location_type_id, address?, latitude, longitude, is_active, created_at)`

- PK `{id}`. CK `{name}` — `CreateLocationCommand` rejects duplicate names.
  `(latitude, longitude)` is **not** a CK: distinct named zones may share/overlap
  coordinates, and the nearest-location algorithm matches by distance, not equality.
- FDs: `id → all`; `name → id`. No transitive dependencies: `address`, coordinates and
  `location_type_id` all describe the location directly.
- NF: BCNF ✓; enforcement defect on `{name}`.
- **Verdict: normalize (enforce CK)** — `UNIQUE(name)`.

### D. `users`

- PK `{id}`; CK `{email}` — already **enforced** (`ix_users_email UNIQUE`).
- FDs: `id → all`; `email → all`. No transitive dependencies (`role_id` is a direct
  attribute; the refresh-token pair and `fcm_token` are 1:1 attributes of the user).
- NF: **BCNF ✓. Verdict: OK as-is.**
- Design notes (outside NF): storing `refresh_token`/`fcm_token` on the row limits users
  to one session/one device; splitting into child tables would be a functional change,
  not a normalization requirement — deliberately not done here.

### E. `tools`

- PK `{id}`. No other CK: `serial_number` is nullable and non-unique by design (serials
  are only unique per manufacturer, and AI-read serials are unreliable).
- FDs: `id → tool_type_id, brand_id, model_id, serial_number, tool_status_id, price, created_at`.
- **The one debatable dependency: `model_id → brand_id`.** If every model determined its
  brand, `tools.brand_id` would be transitively dependent (`id → model_id → brand_id`) —
  a 3NF violation. It does not hold universally: (1) `model_id` is nullable — a tool can
  carry a brand with no model, so `brand_id` cannot be dropped; (2) `models.brand_id` is
  itself optional and partially backfilled, so brand is not always derivable; (3) the hot
  path `GetAllAvailableByTypeAndModelAsync` filters `tools.brand_id` directly through
  `ix_tools_brand_id` — deriving it via a join would degrade the flow's main search query.
- NF: 3NF/BCNF ✓ with respect to the FDs that actually hold.
  **Verdict: intentional denormalization — keep** the co-existence of `brand_id` and
  `model_id`; the residual risk (a tool whose brand disagrees with its model's brand)
  is an application-level consistency rule, recommended as a future validator in
  `CreateToolCommand`/`UpdateToolCommand`, not a schema change.

### F. `tool_photos(id, original_name, tool_id, photo_type_id, upload_date)`

- PK `{id}`. `(tool_id, photo_type_id)` is deliberately **not** unique — multiple photos
  of the same type per tool are allowed; the by-type endpoint returns one representative.
- FDs: `id → all`. NF: **BCNF ✓. Verdict: OK as-is.**

### G. `photo_sessions(id, latitude, longitude, action_type_id, created_at)`

- PK `{id}`. FDs: `id → all`. No CK among coordinates/timestamps.
- NF: **BCNF ✓. Verdict: OK as-is.** (No `user_id` by design — sessions are anonymous
  capture events; user linkage arises later through `tool_assignments`.)

### H. `photos_for_detection(id, photo_session_id, original_name, upload_date)`

- PK `{id}`. FDs: `id → all`. Note the *positive* normalization property: the storage
  path is derived (`detections/{session_id}/{id}.ext`), never stored, so it can never
  disagree with the row. NF: **BCNF ✓. Verdict: OK as-is.**

### I. `detected_tools`

- PK `{id}`. FDs: `id → photo_session_id, tool_type_id, brand_id, model_id, serial_number, confidence, red_flagged`.
- `brand_id`+`model_id` co-existence: same shape as `tools`, with a **stronger**
  justification: a detected-tool row is an immutable *observation snapshot* — it records
  what was seen, independently of how the catalog links models to brands afterwards.
  Snapshot semantics exclude update anomalies by construction. **Keep.**
- **Defect: `tool_assignment_id` is a dead shadow column.** It exists only because the
  domain class had an unmapped navigation property (`DetectedTool.ToolAssignment`), from
  which EF conventions generated a nullable FK + index. Nothing ever writes it (verified:
  no assignment in any handler/service; column is always NULL). Its only reader,
  `PhotoSessionsQueries.GetByUserIdAsync`, is (a) never called by any controller/handler
  and (b) **silently broken** — `dt.ToolAssignment != null` translates over the always-NULL
  column, so the query can never return rows. The real relationship direction is
  `tool_assignments.taken/returned_detected_tool_id → detected_tools`.
- **Verdict: normalize (cleanup)** — drop the column, index, FK and navigation; repair
  `GetByUserIdAsync` to join through the real FKs. Data preservation: assert
  `COUNT(*) WHERE tool_assignment_id IS NOT NULL = 0` before dropping.

### J. `tool_assignments`

- PK `{id}` (surrogate; event entity — take/return of one tool by one user). No composite
  key ⇒ no 2NF concerns despite its "junction" role.
- FDs: `id → all 10 attributes`. `taken_detected_tool_id` is **not** declared a CK: the
  query layer explicitly models it 1:N (`GetByRedFlaggedTakenDetectedToolAsync` returns a
  list), so enforcing uniqueness would contradict the code's contract.
- No transitive dependencies: `user_id` is mutable (transfers re-point it), locations and
  timestamps are facts of the event itself; nothing is derivable from a non-key attribute.
- Inter-attribute constraint (not an FD): `returned_at`, `returned_location_id`,
  `returned_detected_tool_id` are null-together; a `CHECK` constraint could assert it but
  the "active assignment" partial indexes already key off `returned_at IS NULL` alone,
  and all writes go through `ToolAssignment.Return()` which sets all three — acceptable
  as an application invariant.
- NF: **BCNF ✓. Verdict: OK as-is.**

### K. `tool_liabilities`

- PK `{id}`. FDs: `id → all`.
- Attribute-by-attribute redundancy analysis:
  - `price_at_assignment` — **temporal snapshot** of `tools.price` (which is mutable).
    Not derivable ⇒ not a transitive dependency ⇒ classic, justified denormalization.
  - `user_id` — snapshot of *the liable holder*. Not derivable from the assignment,
    because `tool_assignments.user_id` mutates on transfer while liability stays with
    the original taker. Legitimate attribute.
  - `assigned_at` — equals the assignment's `taken_at` at creation and both are
    immutable; redundant but anomaly-free. Kept (dropping saves nothing, costs a join).
  - `tool_id` — derivable via the (immutable) assignment ⇒ formally redundant; kept for
    the direct `liabilities/tool/{id}` endpoint on `ix_tool_liabilities_tool_id`.
    **Intentional denormalization.**
- **Violation to fix: the conditional business FD "at most one OPEN liability per
  assignment"** (`GetOpenByToolAssignmentIdAsync` returns `Option`, i.e. the code assumes
  ≤1) is unenforced — concurrent creates could open two. Full-history uniqueness must NOT
  be enforced (a future transfer fix will close holder A's liability and open holder B's
  on the same assignment ⇒ 1:N over time). The precise instrument is a **partial unique
  index**: `UNIQUE(tool_assignment_id) WHERE closed_at IS NULL` — upgrade the existing
  non-unique `ix_tool_liabilities_assignment_open`.
- NF: BCNF ✓ over full-relation FDs. **Verdict: normalize (enforce conditional key);
  keep the snapshots.**

### L. `tool_transfers`

- PK `{id}`. FDs: `id → all`.
- `tool_id` duplicates an attribute reachable via `tool_assignment_id → tool_assignments.tool_id`.
  Since `tool_assignments.tool_id` is immutable and transfer rows are immutable after
  response, **no update anomaly can occur**; the redundancy exists to serve four direct
  read endpoints (`tool-transfers/tool/{toolId}` etc.) on `ix_tool_transfers_tool_id`
  without a join. **Intentional denormalization — keep.**
- `from_user_id` is *not* derivable (snapshot of the holder at initiation; the
  assignment's `user_id` changes when the transfer is accepted). `status` is a plain enum
  attribute. NF: 3NF (strictly: the `tool_id` duplication is cross-relation, not an
  intra-relation FD, so even the formal 3NF test passes). **Verdict: keep.**

## Summary

| Table | Current NF | Violation / defect | Verdict | Action |
|---|---|---|---|---|
| roles | BCNF | CK {title} unenforced | normalize | UNIQUE(title) |
| tool_types | BCNF | CK {title} unenforced | normalize | UNIQUE(title) |
| brands | BCNF | CK {title} unenforced | normalize | UNIQUE(title) |
| tool_statuses | BCNF | CK {title} unenforced | normalize | UNIQUE(title) |
| action_types | BCNF | CK {title} unenforced (by-title endpoint at risk) | normalize | UNIQUE(title) |
| photo_types | BCNF | CK {title} unenforced (by-title lookup at risk) | normalize | UNIQUE(title) |
| location_types | BCNF | CK {title} unenforced | normalize | UNIQUE(title) |
| models | BCNF | CK {title} unenforced; (brand FK already fixed 2026-07-12) | normalize | UNIQUE(title) |
| locations | BCNF | CK {name} unenforced | normalize | UNIQUE(name) |
| users | BCNF | — (email already unique) | OK as-is | — |
| tools | BCNF* | brand/model co-existence; model→brand not universal | intentional denormalization — keep | app-level consistency check (future) |
| tool_photos | BCNF | — | OK as-is | — |
| photo_sessions | BCNF | — | OK as-is | — |
| photos_for_detection | BCNF | — (path derived, not stored) | OK as-is | — |
| detected_tools | BCNF* | dead shadow FK `tool_assignment_id`; broken unused query | normalize (cleanup) | drop column; fix `GetByUserIdAsync` |
| tool_assignments | BCNF | — (detected-tool 1:N is the code contract) | OK as-is | — |
| tool_liabilities | BCNF* | conditional key "one open per assignment" unenforced | normalize (constraint) + keep snapshots | UNIQUE partial index |
| tool_transfers | 3NF/BCNF* | `tool_id` cross-relation duplication (immutable) | intentional denormalization — keep | — |

\* BCNF with respect to intra-relation FDs; the starred rows carry documented,
justified cross-relation redundancy (snapshot or performance).

Note: the task brief said "16 tables"; the snapshot contains **18** (the count predates
`tool_transfers`/`tool_liabilities`). All 18 are audited above.

## Planned changes (Phase 2)

1. `EnforceReferenceTitleUniqueness` — 9 unique indexes (8 reference titles + locations.name).
   Data-preservation: duplicate check per table before applying (fresh DB verified empty;
   production deploys must dedupe first or the migration fails safely — it cannot corrupt data).
2. `DropDetectedToolAssignmentShadowFk` — remove dead column/index/FK + navigation;
   rewrite `PhotoSessionsQueries.GetByUserIdAsync` over the real FKs.
   Data-preservation: pre-checked `tool_assignment_id IS NOT NULL` count = 0.
3. `EnforceSingleOpenLiability` — replace `ix_tool_liabilities_assignment_open` with the
   UNIQUE variant. Data-preservation: pre-check no assignment has >1 open liability.

Multi-tenancy: none of these block a future `company_id`. Unique keys would widen to
`(company_id, title)` — a straight index swap; the partial unique index likewise gains a
leading column. Recorded in `toolsnap-database` skill.

## Phase 3 — Post-change verification (2026-07-12)

Applied via `dotnet ef database update` against the live PostgreSQL 16 container:
`20260712182636_EnforceReferenceTitleUniqueness`, `20260712183138_DropDetectedToolAssignmentShadowFk`,
`20260712183306_EnforceSingleOpenLiability` — all applied cleanly, zero rows lost
(all pre-checks were 0; the dropped column contained only NULLs).

Verified in `pg_indexes`/`information_schema`:
- 9 unique indexes present (`ix_roles_title`, `ix_brands_title`, `ix_models_title`,
  `ix_tool_types_title`, `ix_tool_statuses_title`, `ix_action_types_title`,
  `ix_photo_types_title`, `ix_location_types_title`, `ix_locations_name`), all `unique=true`.
- `ix_tool_liabilities_assignment_open` is now `unique=true` (partial, `closed_at IS NULL`).
- `detected_tools.tool_assignment_id` no longer exists.
- Functional proof: inserting two `roles` rows with the same title fails with
  `duplicate key value violates unique constraint "ix_roles_title"`; the transaction
  rolls back atomically (0 residual rows).

### Final normal-form statement

All 18 tables are in **BCNF with respect to their intra-relation functional
dependencies**, and every candidate key that the application logic relies on is now
**enforced by the DBMS** (surrogate `id` PKs, `users.email`, all reference titles,
`locations.name`, and the conditional key "one open liability per assignment").
Three documented cross-relation redundancies remain by deliberate choice:

1. `tools.brand_id` ∥ `tools.model_id` — brand is not always derivable from model
   (nullable both sides); direct brand filtering serves the availability search hot path.
2. `detected_tools.brand_id`/`model_id`/`serial_number` — immutable observation snapshot;
   update anomalies impossible by construction.
3. `tool_liabilities.price_at_assignment`/`user_id` (temporal snapshots of mutable
   sources — not redundancies in the FD sense), `tool_liabilities.tool_id` and
   `tool_transfers.tool_id`/`from_user_id` (immutable-source copies serving direct,
   indexed read endpoints; update anomalies impossible because both source and copy
   are immutable after creation).
