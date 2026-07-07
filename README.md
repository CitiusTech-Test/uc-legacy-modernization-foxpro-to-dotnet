# HealthFox — FoxPro → .NET 8 Modernization POC

A **repeatable, end-to-end demonstration** of lifting a legacy Visual FoxPro 9.0
line-of-business application onto a modern .NET 8 stack — assessment, migration,
data lift, tests, and a running app — using a synthetic healthcare back-office
as the specimen.

This repo is framed as a **customer demo / playbook**: the same seven steps used
here scale to a real FoxPro estate.

> ⚠️ **All data is synthetic.** No real patient information is present anywhere in
> this repository. The legacy sign-on uses an intentionally hard-coded demo
> credential to illustrate a discovery finding — see BR-23.

---

## The story in 60 seconds

**Before** — `legacy/`: a Visual FoxPro clinic app. Procedural `.prg` code, logic
welded into forms, six free DBF tables, `SET RELATION` joins, single-character
status codes, and `REPORT FORM` output. ~1,230 lines exhibiting the patterns
that dominate real VFP systems.

**After** — `src/`: a cleanly layered .NET 8 solution. Pure domain rules,
application services returning a `Result<T>`, EF Core over a relational schema,
a REST API, and a Blazor UI — with every business rule ported faithfully and
covered by tests.

**Proof** — `tools/` migrates the DBF data into SQL and reconciles the numbers;
`docs/` shows legacy-vs-modern behavior side by side; `tests/` locks it in.

---

## Repository layout

```
legacy/     Visual FoxPro 9.0 app (.prg forms & programs, .mpr menu, .frx reports, DBF generator)
src/        .NET 8 solution
  HealthFox.Domain          entities, enums, pure business-rule classes (BR-xx)
  HealthFox.Application     use-case services, DTOs, repository abstractions
  HealthFox.Infrastructure  EF Core DbContext, repositories, seeding
  HealthFox.Api             ASP.NET Core Web API (Swagger)
  HealthFox.Web             Blazor Server UI
tools/
  DbfMigrator               DBF → SQL data-migration utility
tests/
  HealthFox.Tests           60 xUnit tests (domain rules + service integration)
MIGRATION_ASSESSMENT.md     inventory, dependency map, complexity scoring, migration order
docs/
  BUSINESS_RULES_TRACEABILITY.md   BR-xx: FoxPro source → .NET location → test
  FUNCTIONAL_COMPARISON.md         legacy vs. modern behavior, worked numbers
```

---

## Quickstart

**Prerequisites:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
Python 3 is only needed if you want to regenerate the legacy DBF files.

```bash
# 1. Build everything and run the tests
dotnet test src/HealthFox.sln          # 60 tests, all green

# 2. (Optional) regenerate the synthetic legacy DBF tables
python legacy/data/generate_dbf.py

# 3. Migrate the legacy DBF data into a fresh SQLite database
dotnet run --project tools/DbfMigrator -- --db healthfox.db --reset

# 4a. Run the REST API (Swagger at the app URL /swagger)
dotnet run --project src/HealthFox.Api

# 4b. …or run the Blazor UI
dotnet run --project src/HealthFox.Web
```

Both the API and the Web app **auto-create the schema and seed synthetic data on
first run** (`Data Source=healthfox.db` by default), so you can launch either one
without step 3. Use the migrator when you want to demonstrate the *data lift*
from the actual DBF files.

### DbfMigrator options

| Flag | Default | Meaning |
|------|---------|---------|
| `--dbf <dir>` | auto-detected `legacy/data` | Source folder of `.dbf` files |
| `--db <file>` | `healthfox.db` | Target SQLite database |
| `--reset` | off | Drop & recreate the schema before loading |

---

## The repeatable playbook

The delivery pattern this POC demonstrates, step by step:

1. **Stand up / inventory the legacy app.** Catalog forms, programs, tables,
   reports, and menus. → `legacy/`, §1 of the assessment.
2. **Assess.** Build a dependency map, score each module for complexity, and
   sequence the work to retire risk early. → `MIGRATION_ASSESSMENT.md`.
3. **Model the target.** Replace free DBF tables with a relational EF Core
   schema; map single-char codes to enums losslessly. → `HealthFox.Infrastructure`,
   `HealthFox.Domain/Enums/StatusCodes.cs`.
4. **Port business rules into a pure domain layer**, tagged `BR-xx`, with no UI
   or data dependencies. → `HealthFox.Domain/Rules`.
5. **Wrap rules in application services** (validation, orchestration, the
   billing/scheduling coupling) behind clean interfaces. → `HealthFox.Application`.
6. **Migrate the data** with a utility that reads the DBFs and loads SQL, then
   reconcile. → `tools/DbfMigrator`.
7. **Deliver the app + evidence:** REST API, Blazor UI, unit tests, and a
   side-by-side functional comparison. → `src/HealthFox.Api`, `HealthFox.Web`,
   `tests/`, `docs/FUNCTIONAL_COMPARISON.md`.

---

## Business-rule fidelity

All 22 core rules (BR-01..BR-22) are ported verbatim — same constants (13% HST,
10% senior discount, age 65, $50/$25 cancellation fees) and same order of
operations. See [`docs/BUSINESS_RULES_TRACEABILITY.md`](docs/BUSINESS_RULES_TRACEABILITY.md)
for the full FoxPro-source → .NET-location → test matrix, and
[`docs/FUNCTIONAL_COMPARISON.md`](docs/FUNCTIONAL_COMPARISON.md) for worked
numbers proving parity.

Two rules are deliberately **not** carried forward as-is: BR-23 (hard-coded
credentials — a security anti-pattern to replace with real identity) and BR-24
(soft delete — represented by the `Active` flag). Both are documented.

---

## Tech stack

.NET 8 · ASP.NET Core Web API · Blazor Server · Entity Framework Core 8 (SQLite)
· xUnit · DbfDataReader. Legacy specimen: Visual FoxPro 9.0 (`.prg` / `.dbf` /
`.frx` / `.mpr`).
