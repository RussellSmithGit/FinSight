# Copilot Instructions for FinSight

## Build, test, and lint commands

Use PowerShell from the repository root (`M:\Dev\git\FinSight`).

```powershell
# Restore dependencies
dotnet restore

# Build the full solution
dotnet build .\FinSight.slnx --no-restore --verbosity quiet

# Build only the web app
dotnet build .\src\FinSight.Web\FinSight.Web.csproj --no-restore --verbosity minimal

# Run the web app
dotnet run --project .\src\FinSight.Web\FinSight.Web.csproj
```

Database setup/update (SQL Server/LocalDB), applying all migration scripts in order:

```powershell
Get-ChildItem .\database\*.sql | Sort-Object Name | ForEach-Object {
  sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i $_.FullName
}
```

Testing/linting status in this repo:

- There are currently no test projects in `FinSight.slnx`, so there is no single-test command yet.
- There is no dedicated lint command configured; use `dotnet build` for compile/analyzer feedback.

## High-level architecture

FinSight is a Blazor Server (`InteractiveServer`) app with a strict layered split:

- `src\FinSight.Core`: domain models/enums + repository interfaces (`I*Repository`).
- `src\FinSight.Data`: ADO.NET repositories implementing those interfaces, using stored procedures only (`SqlConnectionFactory`, `StoredProc(...)`, `AddParam(...)`).
- `src\FinSight.Web`: UI pages/components, app services (PDF/reporting/math), and HTTP endpoints for auth/passkeys.
- `database\`: ordered SQL scripts (`01_...sql`, `02_...sql`, …) that define schema/procedures and incremental migrations.

Request/data flow is: Blazor page/component -> Core abstraction (`I*Repository`) -> Data repository -> SQL stored procedures. There is no EF Core path.

Security/visibility is two-layered:

1. Route/page auth via `[Authorize]` and cookie auth/passkey login endpoints.
2. Per-page permission gating via logical page keys (`PageKeys`), `PageAccessService`, nav filtering (`NavMenu`), and `<RequirePage PageKey="...">` wrappers.

## Key repository conventions

- **DB-first changes are additive and numbered.** Add a new next-numbered SQL file in `database\` for schema/proc/seed updates; keep scripts idempotent where possible.
- **Stored procedure result shape must match repository mappers.** If a proc SELECT changes, update the corresponding mapper in `src\FinSight.Data\Repositories\*Repository.cs` in the same change.
- **When adding a secured page, wire all four surfaces together:**
  1. Add a key/display name in `PageKeys`.
  2. Add nav visibility in `NavMenu` (`_show` / `_showAny`).
  3. Wrap page content in `<RequirePage PageKey="...">`.
  4. Add a DB migration that inserts admin `PagePermissions` for the new key.
- **Transaction import uses TVP contract sync.** When import columns change, update all three together: `dbo.TransactionImportType`, `usp_Transaction_BulkImport`, and `TransactionRepository.ToRecords(...)`.
- **Transfer semantics are explicit From/To user flows.** Transfer-typed transactions (and custom transfer estimate entries) use `FromUserId`/`ToUserId`; expense/income effects are derived from direction rather than generic `ForKind`.
- **Fluent option loops should stay keyed.** Keep `@key` on repeated `FluentOption` rendering to avoid stale option instance reuse in Blazor.
