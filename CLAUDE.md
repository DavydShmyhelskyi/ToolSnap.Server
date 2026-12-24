# CLAUDE.md: ToolSnap server

Entry point for AI assistants. Everything needed to work here is in this repository; the files below are loaded with this one.

@AI_CONTEXT.md
@AI_RULES.md
@CONTRIBUTING_AI.md

## What this is

ToolSnap keeps track of a construction company's tools and vehicles: who holds what, where, in what condition. This repository is the
API and two background workers: ASP.NET Core 10, Clean Architecture, CQRS (MediatR), PostgreSQL through EF Core 10, LanguageExt
(`Either`, `Option`), Google Gemini for photo recognition, Firebase for push.

Clients live in other repositories: the admin panel (`ToolSnap.AdminReact`) and the mobile app (`ToolSnap.Flutter`). Installed apps
are updated late, so the API must stay compatible with older versions. Release the server first.

## Commands

```bash
dotnet build
dotnet format whitespace --folder . --verify-no-changes
dotnet test tests/ToolSnap.UnitTests                      # no database
dotnet test tests/ToolSnap.IntegrationTests               # needs TOOLSNAP_TEST_CONNECTION
dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Api --output-dir Persistence/Migrations
docker compose up -d                                      # the whole system, see README
mkdocs serve                                              # public documentation, docs/site
```

Always point `TOOLSNAP_TEST_CONNECTION` at a separate PostgreSQL. Without it the tests use the server from User Secrets.

## Team rules

These are the rules of the whole ToolSnap team, for people and AI assistants alike. `CONTRIBUTING.md` has the full process.

- **Order of work:** issue with yes/no acceptance criteria → short branch `type/topic` → pull request → green CI → squash merge.
  Nobody pushes to the default branch; it is protected.
- **Ready to start:** the goal, the acceptance criteria and the affected parts (server, panel, app) are clear. If not, clarify first
  and do not guess.
- **One change per pull request.** Aim for up to 400 changed lines without generated code. A refactoring, a dependency update, mass
  formatting and a workflow change each go in their own pull request.
- **Conventional Commits** in Ukrainian: `feat: …`, `fix: …`, `docs: …`. The pull request title becomes the commit.
- **Undo with `revert`,** never with `reset` and a force push. A published tag is never moved.
- **Every code change comes with its documentation.** In the same pull request update whatever the change made untrue: `README.md`,
  `docs/`, the public site `docs/site/` with its screenshots, `CHANGELOG.md` (`Unreleased`), these instructions. If nothing needs
  updating, say so in the pull request.
- **Refactoring keeps behaviour:** tests pass before and after without being edited.
- **A test must be able to fail:** run it against the code without your change. Never skip, delete or weaken a test or a CI check to get
  a green result, and never add `continue-on-error`.
- **Secrets** live in environment variables, User Secrets or GitHub Secrets. A secret that reached git is compromised: replace the key,
  deleting the line is not enough. Do not pass secrets or real personal data to AI tools.
- **Only invented data** in tests, screenshots, issues and documentation. No personal files or local machine paths in the repository.
- **Significant decision → ADR** in the server repository (`docs/adr/`): status, context, decision, consequences.
- **Known shortcut → issue** that says what was left out, why, what it costs and when it is to be repaid.
- **Incident:** restore the service first (roll back), then look for the cause, then write a blameless postmortem with owned actions.
- **The person who merges answers for the change,** whoever or whatever wrote it. Read the whole diff; check every function, number and
  claim an AI produced against the code. State plainly what was not verified.

## Ask before

- deleting data or applying a migration that loses data;
- changing token claims, sign-in, encryption keys or rights of a route;
- breaking the API contract, the phone queue format or an error code;
- adding a framework or a paid service.
