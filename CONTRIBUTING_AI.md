# CONTRIBUTING_AI.md: how to make a change

`CONTRIBUTING.md` describes the process for everyone; `CLAUDE.md` has the team rules. This file is the working checklist.

## Before editing

1. Read the acceptance criteria. Name what is unclear instead of guessing.
2. Follow the call: controller → command → handler → repository → table. Read the code, not only the documentation.
3. Search for every use of what you change, in the clients too when a DTO, route or error code changes.
4. Say which files will change and whether a migration is needed.

## While editing

- Touch only what the task needs. Report unrelated problems, do not fix them on the way.
- Follow the neighbouring code. Add an abstraction only when there is a second use for it.
- No stubs in production code. A new command is finished with its validator, refusals, rights and tests.

## Recipes

**Endpoint of an existing entity:** command and handler → validator → controller action with a policy → DTO → refusal in the error
factory and `ErrorCatalog` → line in `RouteAccess.tsv` → test.

**Field of an existing entity:** entity → EF configuration → commands and validators → DTO → migration → sync snapshot, if phones need
the field → test → `docs/er-diagram.md`.

**New entity:** see `AI_CONTEXT.md`.

**Gemini** (`src/Detection`): the key and model come from `GeminiSettings`; the prompt is built in `DetectionPromptBuilder` and the answer
is read by `GeminiResponse`, so change both together. Every call counts towards the company's daily limit. Tests must not call the real
service.

## Dangerous places

| Place | What can go wrong |
|---|---|
| `JwtTokenGenerator`, sessions, `RefreshCookie` | clients read the claims; people are signed out |
| `ApplicationDbContext`, tenant filters | one company sees another's data |
| `SyncController`, sync journal | phones silently miss a change or their queue gets stuck |
| DTOs and routes | an older installed app stops working |
| `Encryption` settings | data cannot be decrypted |
| `Program.cs` | order of authentication, CORS and limits |

## Before the pull request

- [ ] formatting, build and tests pass locally; the new test fails without the change
- [ ] documentation updated in the same pull request (`README.md`, `docs/`, `docs/site/`, `CHANGELOG.md`)
- [ ] no secrets, real personal data or local paths in the diff
- [ ] the description says what changed and why, how to check it, the risks, the migration and what was not verified
