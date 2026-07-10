# FinSight

FinSight is a .NET 10 Blazor Web App for personal finance analysis: transaction import, categorization, transfer tracking, annual estimates, retirement what-if projections, and PDF reporting.

## What the codebase does

- Imports account transactions from CSV into SQL Server using TVP-based bulk procedures.
- Supports category management, including category types (`Expense`, `Income`, `Transfer`, `Investment`) and priority buckets for planning.
- Tracks transaction attribution per person (`ForKind` / `ForUserId`) and transfer flow (`FromUserId` / `ToUserId`).
- Provides planning pages:
  - **Annual Estimate**: baseline expenses/income, custom entries (expense/income/transfer), and per-person filtering.
  - **Retirement 401k What-If**: withdrawal simulation with COLA-adjusted expenses and finite custom income streams.
  - **Asset Division** and **Spousal Support** analysis pages.
- Generates PDFs for annual estimate, category summary, asset division, spousal support, and retirement what-if.

## Architecture

| Path | Purpose |
|---|---|
| `src/FinSight.Core` | Domain models, enums, and repository interfaces |
| `src/FinSight.Data` | ADO.NET + stored procedure repositories (`Microsoft.Data.SqlClient`) |
| `src/FinSight.Web` | Blazor Server UI, endpoints, and app services |
| `database/` | Ordered SQL scripts for schema, procedures, seed data, and incremental migrations |

### Key implementation details

- **UI framework:** Fluent UI Blazor components.
- **Hosting model:** Interactive Server render mode (Blazor Server-style app behavior).
- **Data access:** Stored procedures only (no EF Core).
- **Auth:** Cookie auth + page permission model; passkeys/WebAuthn supported via FIDO2 endpoints.
- **Session behavior:** Idle timeout defaults to 30 minutes with a warning window.

## Getting started (fresh clone)

### 1. Prerequisites

- .NET 10 SDK
- SQL Server (LocalDB works fine for local dev)
- `sqlcmd`

### 2. Clone

```powershell
git clone https://github.com/RussellSmithGit/FinSight.git
cd FinSight
```

### 3. Create the database

```powershell
sqllocaldb start MSSQLLocalDB
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "IF DB_ID('FinSight') IS NULL CREATE DATABASE FinSight;"
```

### 4. Apply database scripts (all migrations)

Run scripts in numeric order so the schema and stored procedures match the current code:

```powershell
Get-ChildItem .\database\*.sql | Sort-Object Name | ForEach-Object {
  sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i $_.FullName
}
```

### 5. Configure app settings (if needed)

Default connection string is in `src\FinSight.Web\appsettings.json`:

```json
"ConnectionStrings": {
  "FinSight": "Server=(localdb)\\MSSQLLocalDB;Database=FinSight;Trusted_Connection=True;TrustServerCertificate=True;"
}
```

If you use a different SQL Server instance, update this value.

### 6. Build and run

```powershell
dotnet restore
dotnet build .\src\FinSight.Web\FinSight.Web.csproj --no-restore --verbosity minimal
dotnet run --project .\src\FinSight.Web\FinSight.Web.csproj
```

### 7. Sign in

Seeded admin credentials (from seed scripts):

- Username: `admin`
- Password: `ChangeMe123!`

Change the password after first login.

## Developer notes

- Prefer adding new DB changes as the next numbered script in `database\`.
- Keep stored procedure result shapes in sync with repository mappers in `src\FinSight.Data`.
- If you add a new secured page, wire page key, nav visibility, `RequirePage`, and DB page permission migration together.
