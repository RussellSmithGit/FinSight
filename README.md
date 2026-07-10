# FinSight
FinSight gives you a unified view of all your financial accounts—banking, credit cards, investments, 401k, and HSA—while analyzing annual trends and forecasting future balances. It turns your financial data into clear insights so you can plan with confidence.

## FinSight Analytics & Forecasting

A .NET 10 Blazor Web App (Fluent UI) for importing account CSVs, categorizing
transactions, linking payments, and generating PDF reports.

### Tech stack & decisions
- **.NET 10**, Blazor Web App (Interactive Server render mode).
- **Fluent UI Blazor** (`Microsoft.FluentUI.AspNetCore.Components`) with a 3-theme
  switcher (Light / Dark / Forest) via `FluentDesignTheme`.
- **SQL Server** for storage (chosen over Cosmos DB: the data is relational —
  payment links, category joins, and time-range report aggregations are SQL's strength).
- **Data access:** ADO.NET (`Microsoft.Data.SqlClient`) using **stored procedures** and
  `ExecuteReaderAsync`. **No Entity Framework Core.**
- **Auth:** cookie authentication backed by stored-procedure credential validation,
  with 30-minute idle timeout (5-minute warning). Passkey/WebAuthn is planned.

### Solution layout
| Project | Purpose |
|---|---|
| `src/FinSight.Core` | Domain models and repository interfaces |
| `src/FinSight.Data` | ADO.NET repositories calling stored procedures |
| `src/FinSight.Web`  | Blazor Web App (Fluent UI) |
| `database/`         | SQL scripts: schema, stored procedures, seed data |

### Getting started
1. Create and populate the database (LocalDB shown; adjust the connection string in
   `src/FinSight.Web/appsettings.json` for SQL Server):
   ```powershell
   sqllocaldb start MSSQLLocalDB
   sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "IF DB_ID('FinSight') IS NULL CREATE DATABASE FinSight;"
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\01_Schema.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\02_StoredProcedures.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\03_SeedData.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\04_ImportProcedures.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\05_CategoryProcedures.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\06_PaymentLinkProcedures.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d FinSight -i database\07_UserAdminProcedures.sql
   ```
2. Run the app:
   ```powershell
   dotnet run --project src\FinSight.Web --launch-profile http
   ```
3. Sign in with the seeded administrator: **`admin` / `ChangeMe123!`** (change it after first login).

### Status
Implemented and verified:
- **Phase 1** scaffold: auth, layout (collapsible nav, avatar/profile popover, theme
  switcher), idle timeout, splash, and the data-access plumbing.
- **Phase 2** CSV import: account create/select, column-mapping wizard, TVP bulk import
  with re-import dedup.
- **Phase 3** categories: user-defined categories CRUD (with color picker) and inline
  per-transaction category assignment.
- **Phase 4** payment links: link a checking/savings payment to its matching credit card
  payment, with auto-suggested matches (same amount, within 7 days), manual linking, and unlink.
- **Phase 6** security admin: define security levels, configure per-page visibility, and
  assign multiple security levels per user. Side-nav and feature pages enforce visibility.

Remaining feature pages (PDF reports, passkey enrollment) are stubbed
for subsequent phases.
