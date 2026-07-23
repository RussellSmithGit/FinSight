# Copilot instructions for FinSight

## Build, run, and data setup commands

Use PowerShell from the repository root.

```powershell
# restore once
dotnet restore

# build app project
dotnet build .\src\FinSight.Web\FinSight.Web.csproj --no-restore --verbosity minimal

# build Angular-hosted app project
dotnet build .\src\FinSight.Web.Angular\FinSight.Web.Angular.csproj --no-restore --verbosity minimal

# optional: build full solution
dotnet build .\FinSight.slnx --no-restore --verbosity quiet

# run app
dotnet run --project .\src\FinSight.Web\FinSight.Web.csproj

# run Angular-hosted app
dotnet run --project .\src\FinSight.Web.Angular\FinSight.Web.Angular.csproj
```

Database setup (LocalDB + ordered SQL migrations):

```powershell
sqllocaldb start MSSQLLocalDB
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "IF DB_ID('FinSight') IS NULL CREATE DATABASE FinSight;"
Get-ChildItem .\database\*.sql | Sort-Object Name | ForEach-Object {
  sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i $_.FullName
}
```

There are currently no test projects in `FinSight.slnx` and no repo-specific lint command.

## High-level architecture

- `src/FinSight.Core`: domain models/enums and repository interfaces.
- `src/FinSight.Data`: ADO.NET repository implementations registered by `AddFinSightData`; data access is stored-procedure based (no EF Core).
- `src/FinSight.Web`: Blazor Server UI (Fluent UI), app services, auth/passkey endpoints, and PDF generation.
- `src/FinSight.Web.Angular`: ASP.NET Core host for Angular UI, reusing FinSight auth/passkey endpoints and app services.
- `database/`: ordered, additive SQL scripts that define schema, procs, seed data, and feature migrations.

Cross-cutting flow to keep in mind:

1. UI pages call repository interfaces from Core.
2. Data layer executes SQL stored procedures and maps result sets to Core models.
3. Many reporting/planning pages (Annual Estimate, Retirement What-If, Reports) are driven by `usp_Report_CategoryForMatrix` output and then apply page-specific weighting logic in C#.

Auth model:

- Cookie auth is configured in `Program.cs`.
- Login/logout and passkey ceremonies are handled by HTTP endpoints (`/auth/*`) because cookies must be written on normal HTTP responses, not over the Blazor SignalR circuit.
- Passkeys use FIDO2 begin/complete endpoints with ceremony state in session.

## Key repository conventions

### 1. DB-first feature wiring is required

When changing persistence or query shape, update all related layers together:

- next numbered script in `database/`
- stored procedure/type definitions
- repository mapping code in `src/FinSight.Data\Repositories\`
- Core model/interface shape in `src/FinSight.Core\`

Example: import TVP changes require synchronized updates to `dbo.TransactionImportType`, `usp_Transaction_BulkImport`, and `TransactionRepository.ToRecords`.

### 2. Secured page additions must be wired in multiple places

For a new permission-gated page, wire all of:

1. `PageKeys` constant + display name
2. nav visibility in `NavMenu.razor`
3. page content wrapped in `<RequirePage PageKey="...">`
4. DB migration that inserts admin `PagePermissions` row for that page key

### 3. Transfer semantics are first-class and must stay consistent

- Transfer transactions use `FromUserId`/`ToUserId` and are treated as expense for source user and income for destination user.
- Annual Estimate custom entries support transfer entries (`IsTransfer`, `FromUserId`, `ToUserId`) and are folded into transfer rows.
- Retirement What-If includes transfer-out in person expense and transfer-in as income streams.

Any change to transfer behavior should be checked across Transactions, Annual Estimate, Retirement What-If, models, repository mapping, and SQL procs.

### 4. FluentDataGrid usage has project-specific rules

- If a grid uses `<LoadingContent>`, wrap columns in explicit `<ChildContent>`.
- For large editable grids, use click-to-edit with native `<select>` instead of rendering a Fluent select in every row.
- In grid data providers, use `CancellationToken.None` for cheap DB loads where this repo already does so (to avoid Blazor circuit issues from SqlClient cancellation races).

### 5. Styling with Fluent components: prefer global CSS for component-root elements

When styling rendered Fluent component roots (for example `<fluent-card>`), scoped `.razor.css` selectors often will not apply as expected; place those rules in `src/FinSight.Web\wwwroot\app.css` or use `::deep` where appropriate.
