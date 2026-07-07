# Functional Comparison — Legacy FoxPro vs. Modernized .NET

Side-by-side behavior for the key workflows. The numbers below are the actual
outputs: the legacy figures come from `programs/billing.prg` / `appoint.prg`
logic (and the seeded `billing.dbf`); the .NET figures come from
`HealthFox.Domain.Rules` and are asserted in `tests/HealthFox.Tests`. The two
match exactly by design.

All data is **synthetic**. Constants: HST 13%, senior discount 10% (age ≥ 65).

---

## Workflow 1 — Charge calculation (BR-06..BR-10)

Given a service fee, apply senior discount → insurance → tax → patient
responsibility, in that order.

| # | Patient / payer | Service | Legacy result | .NET result | Match |
|---|-----------------|---------|---------------|-------------|:----:|
| 1 | Senior (71), OHIP (provincial 100%) | OFFICE $85, non-taxable | disc 8.50 → fee 76.50 → ins 76.50 → tax 0 → **pat $0.00** | **$0.00** | ✅ |
| 2 | Adult (35), Sun Life (private 80%) | PHYSIO $95, taxable | ins 76.00 → tax 2.47 → **pat $21.47** | **$21.47** | ✅ |
| 3 | Adult (40), Self-pay (0%) | XRAY $140, taxable | ins 0 → tax 18.20 → **pat $158.20** | **$158.20** | ✅ |
| 4 | Senior (70), Manulife (private 70%) | CONSUL $220, non-taxable | disc 22.00 → fee 198.00 → ins 138.60 → **pat $59.40** | **$59.40** | ✅ |
| 5 | Adult (50), provincial 80% | DERMA $300 cosmetic, taxable | cosmetic carve-out → ins 240.00 → tax 7.80 → **pat $67.80** | **$67.80** | ✅ |

> Row 2 is the seeded open charge `B000000002` and drives the A/R aging total
> (`$21.47`) shown in Workflow 4.

**Legacy (FoxPro):**
```foxpro
* billing.prg > CalcCharge (abridged)
lnDisc = IIF(IsSenior(dob), ROUND(lnBase * 0.10, 2), 0)
lnDiscFee = lnBase - lnDisc
IF llProvince AND lcSpec <> "COSMETIC"
    lnInsPaid = lnDiscFee
ELSE
    lnInsPaid = ROUND(lnDiscFee * lnInsPct, 2)
ENDIF
IF llTaxable AND NOT (llProvince AND lcSpec <> "COSMETIC")
    lnTax = ROUND((lnDiscFee - lnInsPaid) * 0.13, 2)
ENDIF
lnPatResp = MAX(lnDiscFee - lnInsPaid + lnTax, 0)
```

**Modern (.NET):** `ChargeCalculator.Calculate(patient, payer, service)` — same
order, same `Math.Round(..., 2)`, returns a `ChargeBreakdown`.

---

## Workflow 2 — Book an appointment (BR-17, BR-18)

| Scenario | Legacy | .NET | Match |
|----------|--------|------|:----:|
| Valid patient + active provider whose specialty matches the service, free slot | Books, status `S` | `BookAsync` → Scheduled | ✅ |
| Provider specialty ≠ service specialty | Rejected | `"Provider specialty does not match the service."` | ✅ |
| Overlapping slot for same provider/day | Rejected | `"Provider is already booked for that time."` | ✅ |
| Inactive provider | Rejected | `"Unknown or inactive provider."` | ✅ |

---

## Workflow 3 — Complete a visit → auto-post charge (BR-15, BR-19)

| Step | Legacy | .NET | Match |
|------|--------|------|:----:|
| `S → D` directly | Rejected (must pass C, I) | `SetStatusAsync` rejects illegal transition | ✅ |
| `S → C → I → D` | Allowed; on `D`, posts charge | Allowed; on Completed, `BillingService.PostAsync` runs | ✅ |
| Charge appears on patient ledger | New BILLING row, balance updated | New charge row + balance side effect | ✅ |

---

## Workflow 4 — Payments & A/R aging (BR-13, BR-14, BR-22)

Starting from the seed (`P0000003` owes **$21.47**, 70 days old → bucket `60`):

| Action | Legacy | .NET | Match |
|--------|--------|------|:----:|
| Aging report before payment | `60: 21.47`, all others 0 | `60: $21.47` | ✅ |
| Apply $21.47 payment (FIFO) | Oldest open charge → Paid, balance 0 | `ApplyPaymentAsync` → charge Paid, balance $0.00 | ✅ |
| Apply $0 / negative | Rejected | `"Payment amount must be positive."` | ✅ |

Aging buckets (as-of minus bill date): `≤30 CURRENT`, `31–60 → 30`,
`61–90 → 60`, `91+ → 90+` — identical in `AgingBucket()` and
`AgingCalculator.Bucket`.

---

## Reconciliation via the data migrator

Running the DBF→SQL utility over the seeded tables reproduces the same figures,
proving the lift preserves financial state:

```
$ dotnet run --project tools/DbfMigrator -- --db healthfox.db --reset
Migration complete. Rows loaded:
  payers            5
  service_codes     6
  providers         5
  patients          8
  appointments      5
  charges           2

Open patient A/R migrated: $21.47
```

---

## Summary of differences (by design, not defects)

| Aspect | Legacy | Modern | Why |
|--------|--------|--------|-----|
| Auth | Hard-coded `ADMIN/clinic` (BR-23) | Not ported | Security; replace with real identity |
| Persistence | Free DBF + work areas | EF Core relational schema | Integrity, concurrency, tooling |
| Status values | Single chars (`S`,`O`,`M`) | Enums | Type safety; lossless mapping retained |
| Logic location | Inside forms/`.prg` | Pure domain + services | Testability, reuse across API + UI |
| Reports | `REPORT FORM` | DTOs → Blazor/API | Web delivery |
