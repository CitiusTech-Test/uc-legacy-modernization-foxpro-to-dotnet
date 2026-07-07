# Migration Assessment — HealthFox (Visual FoxPro 9.0 → .NET 8)

This assessment inventories the legacy Visual FoxPro back-office application in
[`legacy/`](legacy/), maps its dependencies, scores each module for migration
complexity, and recommends an execution order. It is the artifact a delivery
team would produce in the **discovery** phase, before writing any .NET code.

> Scope note: this is a representative POC. The legacy app is intentionally
> small (~1,230 lines across 15 source files) but exhibits the patterns that
> dominate real VFP estates: procedural code, global state, UI/data coupling,
> free DBF tables with natural keys, and `SET`-command-driven work areas.

---

## 1. Inventory

### 1.1 Forms (UI)

| Form | Lines | Purpose | FoxPro patterns present |
|------|------:|---------|-------------------------|
| `forms/frmLogin.prg` | 42 | Sign-on gate | Hard-coded credentials (BR-23), global `gnLoggedIn` / `gcUser` |
| `forms/frmPatient.prg` | 74 | Patient search + edit | Direct `SEEK`/`REPLACE`, grid bound to work area, inline validation |
| `forms/frmAppoint.prg` | 86 | Scheduling | `SET RELATION`, cursor-bound grid, status buttons call business PRG |
| `forms/frmBilling.prg` | 55 | Charge posting & payments | Reads/writes `BILLING` work area directly, calls `CalcCharge` |
| `forms/frmReports.prg` | 38 | Report launcher | Builds cursors, sends to `REPORT FORM` |

### 1.2 Programs (business logic)

| Program | Lines | Responsibility | Business rules |
|---------|------:|----------------|----------------|
| `main.prg` | 101 | Environment setup, table opens, sign-on, menu launch, teardown | Startup/global state |
| `programs/setup.prg` | 107 | Creates the 6 DBF tables + indexes (no formal DDL) | Schema definition |
| `programs/patient.prg` | 153 | Patient domain logic | BR-01..BR-05 |
| `programs/appoint.prg` | 184 | Scheduling logic | BR-15..BR-20 |
| `programs/billing.prg` | 198 | Charge calc, posting, payments, aging | BR-06..BR-14 |
| `programs/reports.prg` | 74 | Daily schedule + A/R aging cursors | BR-21, BR-22 |
| `programs/gendata.prg` | 82 | Synthetic demo data (VFP-native) | — (test data) |

### 1.3 Data (free DBF tables)

| Table | Key | Rows (seed) | Notes |
|-------|-----|------------:|-------|
| `PAYTYPE` | `paycode` | 5 | Insurance %, provincial flag |
| `SVCCODE` | `code` | 6 | Fee schedule, taxable flag, specialty |
| `PROVIDER` | `npi` | 5 | Specialty, active flag |
| `PATIENT` | `mrn` | 8 | Demographics + denormalized `balance` |
| `APPOINT` | `apptid` | 5 | FK to patient/provider by natural key, single-char `status` |
| `BILLING` | `billid` | 2 | Charge breakdown, single-char `status`, `posted` flag |

### 1.4 Reports & Menu

| Artifact | Purpose |
|----------|---------|
| `reports/rptSchedule.frx.txt` | Daily schedule layout (FRX rendered as text for the POC) |
| `reports/rptAging.frx.txt` | A/R aging layout |
| `menus/mainmenu.mpr` | Top menu bar wiring forms together |

---

## 2. Dependency Map

```
                         main.prg  (startup, globals, menu)
                             │
        ┌───────────┬────────┼─────────┬────────────┐
        ▼           ▼        ▼         ▼            ▼
   frmLogin    frmPatient  frmAppoint  frmBilling  frmReports
        │           │        │            │            │
        │           ▼        ▼            ▼            ▼
        │      patient.prg  appoint.prg  billing.prg  reports.prg
        │           │        │   │        │   ▲          │
        │           │        │   └────────┘   │          │
        │           │        │  (BR-19 posts) │          │
        ▼           ▼        ▼                ▼          ▼
     ┌──────────────────────────────────────────────────────┐
     │  Free DBF tables: PATIENT PROVIDER APPOINT BILLING     │
     │                   SVCCODE PAYTYPE  (setup.prg)         │
     └──────────────────────────────────────────────────────┘
```

Key edges:

- **Everything depends on the DBF layer** through shared work areas — the
  central coupling problem the migration untangles behind repositories.
- **`billing.prg` is depended on by both `frmBilling` and `appoint.prg`**:
  completing an appointment (BR-19) auto-posts a charge. This cross-module call
  is the single most important behavior to preserve.
- **`reports.prg` reads three tables** (APPOINT, PROVIDER/PATIENT, BILLING) via
  `SET RELATION`; it is read-only.
- **Reference tables (`PAYTYPE`, `SVCCODE`, `PROVIDER`)** have no inbound
  dependencies — they are pure lookups and therefore the safest starting point.

---

## 3. Complexity Scoring

Each module is scored 1 (low) – 5 (high) on four factors, then ranked by the
weighted total. Factors: **LOC**, **rule density** (# business rules), **data
coupling** (work areas touched), **cross-module reach**.

| Module | LOC | Rule density | Data coupling | Cross-module | Score | Band |
|--------|:---:|:---:|:---:|:---:|:---:|:---:|
| `billing.prg` | 4 | 5 (BR-06..14) | 4 (PATIENT, BILLING, SVCCODE, PAYTYPE) | 4 (called by appoint + UI) | **17** | 🔴 High |
| `appoint.prg` | 4 | 4 (BR-15..20) | 4 (APPOINT, PATIENT, PROVIDER, SVCCODE) | 3 (calls billing) | **15** | 🟠 Med-High |
| `patient.prg` | 3 | 3 (BR-01..05) | 2 (PATIENT, PAYTYPE) | 2 | **10** | 🟡 Medium |
| `reports.prg` | 2 | 2 (BR-21,22) | 3 (read-only, 3 tables) | 1 | **8** | 🟢 Low-Med |
| `setup.prg` | 3 | 0 | 5 (defines all) | 1 | **9** | 🟡 Medium (one-off) |
| Reference data (`PAYTYPE`/`SVCCODE`/`PROVIDER`) | 1 | 0 | 1 | 1 | **4** | 🟢 Low |
| Forms (each) | 2 | 1 | 3 | 2 | **8** | 🟢 Low-Med |

**Interpretation.** Billing concentrates the financial rules *and* is invoked
from two directions, so it carries the most risk and must be covered by tests
first. Appointment scheduling is second because of the workflow state machine
and its auto-post coupling to billing. Patient, reports, and reference data are
comparatively mechanical.

---

## 4. Recommended Migration Order

The order maximizes early risk-reduction: build the schema and safe lookups
first, then the highest-risk rules (with tests) while dependencies are minimal,
then scheduling, then the thin UI last.

| Wave | Work | Rationale | Delivered in this POC |
|:---:|------|-----------|-----------------------|
| **0** | Relational schema + EF Core model; DBF→SQL migrator | Nothing runs without data; reference tables have no deps | `HealthFox.Infrastructure`, `tools/DbfMigrator` |
| **1** | Reference domain (Payer, ServiceCode, Provider) | Pure lookups, zero inbound deps, unblock everything | `Domain/Entities`, `ReferenceService` |
| **2** | **Billing rules** (BR-06..BR-14) + unit tests | Highest complexity/risk; lock behavior with tests before anything calls it | `ChargeCalculator`, `AgingCalculator`, `BillingService` |
| **3** | Patient domain (BR-01..BR-05) | Medium; billing preview needs a patient + payer | `PatientValidator`, `IdGenerator`, `PatientService` |
| **4** | Scheduling (BR-15..BR-20) incl. auto-post to billing | Depends on billing + patient + provider | `AppointmentWorkflow`, `SlotChecker`, `AppointmentService` |
| **5** | Reporting (BR-21, BR-22) | Read-only, depends on all above | `ReportService` |
| **6** | UI (Blazor) + REST API | Thin layer over stabilized services; do last | `HealthFox.Web`, `HealthFox.Api` |

Each wave is independently testable and shippable, which is what makes the
pattern repeatable for the remaining screens/modules in a real estate.

---

## 5. Target Architecture (what each layer replaces)

| Legacy construct | Modern replacement |
|------------------|--------------------|
| Global vars (`gcUser`, `gnLoggedIn`) | Scoped DI services, no shared mutable globals |
| Free DBF tables + `USE`/`SEEK` | EF Core entities + relational schema (`HealthFoxDbContext`) |
| Business logic inside `.prg`/forms | Pure `Domain.Rules` classes + `Application` services |
| `SET RELATION`, work-area joins | Navigation properties + LINQ includes |
| `REPORT FORM` | `ReportService` returning DTOs to Blazor/API |
| Single-char status codes (`S`,`O`,…) | Strongly-typed enums with lossless `StatusCodes` mapping |
| Denormalized `PATIENT.balance` | Preserved as a computed side effect (BR-12/BR-13) for parity |

---

## 6. Risk Register

| Risk | Likelihood | Impact | Mitigation |
|------|:---:|:---:|------------|
| Silent rounding drift in charge math | Med | High | Port `ROUND(...,2)` order exactly; pin with worked-example tests (`ChargeCalculatorTests`) |
| Status-code mapping data loss | Low | High | Bidirectional `StatusCodes` map + round-trip; enum names in DB |
| Auto-post coupling (BR-19) lost | Med | High | Explicit integration test `Completing_visit_autoposts_charge` |
| Denormalized balance divergence | Med | Med | Recompute on post/payment; reconcile open A/R in migrator output |
| DBF encoding / field-type quirks | Med | Med | `N(x,0)` read as int, `N(x,d)` as decimal; migrator converts defensively |
| Hard-coded auth (BR-23) carried forward | Low | High | Flagged as out-of-scope; replace with real identity in production |

---

## 7. Traceability & Validation

- Every business rule is tagged `BR-xx` in the legacy source and mapped to its
  .NET location in [`docs/BUSINESS_RULES_TRACEABILITY.md`](docs/BUSINESS_RULES_TRACEABILITY.md).
- Legacy-vs-.NET behavior for the key workflows is documented with worked
  numbers in [`docs/FUNCTIONAL_COMPARISON.md`](docs/FUNCTIONAL_COMPARISON.md).
- The migrated business logic is covered by 60 xUnit tests in
  [`tests/HealthFox.Tests`](tests/HealthFox.Tests/).
