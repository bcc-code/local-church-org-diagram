---
name: membership-report
description: Generate the org-diagram membership report (every person with a group membership, their groups and group count) as an Excel file with backend_new's `membership-report` CLI command, against the local database or production. Use when the user asks to run, generate or export the membership report.
---

# Membership report

`backend_new`'s `membership-report` command writes one Excel row per person with a membership: `Person UID`, `Name`,
`Groups` (joined by `; `, the membership's title in parentheses when set) and `Group count`, sorted by name. Full
reference: the "Membership report" section of `backend_new/README.md`. It only reads.

The file holds personal data (names, group memberships): write it outside the repository (e.g. `~/Downloads`), never
commit it, and tell the user where it is rather than pasting its contents into the chat.

## Running it

From `backend_new/`:

```bash
dotnet run --project backend -- membership-report --output ~/Downloads/membership-report-$(date +%F).xlsx [--tenant <church ID>]
```

- `--tenant <church ID>`: only that tenant's memberships. Default: every tenant. Ask the user for the church ID if they
  name a church; don't invent one.
- stdout: `Wrote <path>`, then the numbers of persons, memberships and unknown persons (`?`: UIDs the Core API doesn't
  know). Report those to the user. stderr: warnings and errors only. Exit code 1 means it failed and wrote no file.

### Local (dev database)

`ConnectionStrings:Default` comes from `aspire run`, or set it for the Aspire Postgres (port 5433):

```bash
export ConnectionStrings__Default="Host=localhost;Port=5433;Database=org_diagram;Username=org_diagram;Password=org_diagram"
```

The Core API credentials come from user secrets (Development loads them through the launch profile). The local database
may have groups but no memberships: an empty report then is expected.

### Production

Only when the user explicitly asks for production. Production never loads user secrets, so pass everything as
environment variables, with `--no-launch-profile` (the launch profile would make it Development). Never run against
production as Development: Development seeds the local dev user's Global Admin row.

If the user secrets hold `ConnectionStrings:Production` (`dotnet user-secrets list --project backend`), use them without
printing them:

```bash
secrets=$(dotnet user-secrets list --project backend)
secret() { printf '%s\n' "$secrets" | sed -n "s/^$1 = //p"; }
ASPNETCORE_ENVIRONMENT=Production \
ConnectionStrings__Default="$(secret 'ConnectionStrings:Production')" \
CoreApi__ClientId="$(secret 'CoreApi:ClientId')" \
CoreApi__ClientSecret="$(secret 'CoreApi:ClientSecret')" \
dotnet run --project backend --no-launch-profile -- membership-report --output ~/Downloads/membership-report-$(date +%F).xlsx
```

Otherwise ask the user to export the values in the session (`! export ...`) rather than pasting secrets into the chat:

```bash
export ASPNETCORE_ENVIRONMENT=Production
export ConnectionStrings__Default="Host=...;Port=5432;Database=...;Username=...;Password=...;SSL Mode=Require"
export CoreApi__ClientId=... CoreApi__ClientSecret=...
```

The command never changes the production schema. If it fails on a missing column or table, the checkout is ahead of
production: tell the user rather than working around it.

## Errors

| stderr                                              | What to do                                                       |
| --------------------------------------------------- | ---------------------------------------------------------------- |
| `Error: BCC Core API credentials are not configured` | Set `CoreApi__ClientId` and `CoreApi__ClientSecret` (or user secrets locally) |
| A connection error (Npgsql)                         | Check `ConnectionStrings__Default`; locally, that Aspire's Postgres runs (`docker ps`, `org-diagram-postgres`) |
| A Core API HTTP error                               | Retry later; the report needs every name lookup to succeed        |
