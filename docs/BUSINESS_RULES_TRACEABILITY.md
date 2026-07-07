# Business Rules Traceability — FoxPro → .NET

Every business rule is tagged `BR-xx` in the legacy source and re-implemented in
the .NET solution. This matrix maps each rule from its **FoxPro source** to its
**.NET location** and the **test** that locks the behavior. Rounding order and
constants (13% HST, 10% senior discount, $50/$25 fees, age 65) are ported
verbatim.

| Rule | Description | FoxPro source | .NET location | Test |
|------|-------------|---------------|---------------|------|
| **BR-01** | MRN = `P` + 7-digit sequence | `programs/patient.prg` › `NewMRN()` | `Domain/Rules/PatientRules.cs` › `IdGenerator.NextMrn` | `IdGeneratorTests` |
| **BR-02** | Age = completed years as of date | `programs/patient.prg` › `CalcAge()` | `Domain/Rules/AgeCalculator.cs` › `AgeInYears` | `ChargeCalculatorTests` (indirect), `AgingCalculatorTests` |
| **BR-03** | Senior = age ≥ 65 | `programs/patient.prg` › `IsSenior()` | `Domain/Rules/AgeCalculator.cs` › `IsSenior` | `ChargeCalculatorTests.Senior_*` |
| **BR-04** | Patient validation (names, DOB, sex, province, postal, payer) | `programs/patient.prg` › `ValidPatient()` / `ValidPostal()` | `Domain/Rules/PatientRules.cs` › `PatientValidator.Validate` (+ payer check in `Application/Services/PatientService.cs`) | `PatientValidatorTests`, `PatientServiceTests` |
| **BR-05** | New patient: balance 0, active, created stamped once | `programs/patient.prg` › `SavePatient()` | `Application/Services/PatientService.cs` › `CreateAsync` | `PatientServiceTests.Create_assigns_next_mrn_and_persists` |
| **BR-06** | Base fee from `SVCCODE` schedule | `programs/billing.prg` › `CalcCharge()` | `Domain/Rules/ChargeCalculator.cs` | `ChargeCalculatorTests` |
| **BR-07** | Senior discount 10% on base fee | `programs/billing.prg` › `CalcCharge()` | `Domain/Rules/ChargeCalculator.cs` (`SeniorDiscountRate`) | `ChargeCalculatorTests.Senior_discount_applies_before_insurance_split` |
| **BR-08** | HST 13% on patient-responsible portion of taxable, non-provincial lines | `programs/billing.prg` › `CalcCharge()` | `Domain/Rules/ChargeCalculator.cs` (`TaxRate`) | `ChargeCalculatorTests.Nonsenior_private_taxable_*` |
| **BR-09** | Insurance: provincial covers non-cosmetic 100%, else payer % | `programs/billing.prg` › `CalcCharge()` | `Domain/Rules/ChargeCalculator.cs` | `ChargeCalculatorTests.Cosmetic_service_falls_out_of_provincial_full_coverage` |
| **BR-10** | Patient responsibility = discounted − insured + tax, floored at 0 | `programs/billing.prg` › `CalcCharge()` | `Domain/Rules/ChargeCalculator.cs` | `ChargeCalculatorTests.Self_pay_*` |
| **BR-11** | BillId = `B` + 9-digit sequence | `programs/billing.prg` › `NewBillId()` | `Domain/Rules/PatientRules.cs` › `IdGenerator.NextBillId` | `IdGeneratorTests` |
| **BR-12** | Posting writes BILLING row + adds to `PATIENT.balance`; no duplicate | `programs/billing.prg` › `PostBill()` | `Application/Services/BillingService.cs` › `PostAsync` | `BillingServiceTests.Post_*`, `Duplicate_post_is_blocked` |
| **BR-13** | Payment applied FIFO to oldest open; flips to Paid when cleared | `programs/billing.prg` › `ApplyPayment()` | `Application/Services/BillingService.cs` › `ApplyPaymentAsync` | `BillingServiceTests.Payment_applies_fifo_and_marks_charge_paid` |
| **BR-14** | Aging buckets: CURRENT ≤30, 30 ≤60, 60 ≤90, 90+ | `programs/billing.prg` › `AgingBucket()` | `Domain/Rules/PatientRules.cs` › `AgingCalculator.Bucket` | `AgingCalculatorTests` |
| **BR-15** | Legal status transitions (S→C/X/N, C→I/X/N, I→D, terminals) | `programs/appoint.prg` › `CanTransition()` | `Domain/Rules/AppointmentRules.cs` › `AppointmentWorkflow.CanTransition` | `AppointmentWorkflowTests` |
| **BR-16** | ApptId = `A` + 9-digit sequence | `programs/appoint.prg` › `NewApptId()` | `Domain/Rules/PatientRules.cs` › `IdGenerator.NextApptId` | `IdGeneratorTests` |
| **BR-17** | No provider double-booking (slot overlap) | `programs/appoint.prg` › `SlotFree()` | `Domain/Rules/AppointmentRules.cs` › `SlotChecker.IsSlotFree` | `SlotCheckerTests` |
| **BR-18** | Booking: valid patient, active provider, specialty match, free slot; starts Scheduled | `programs/appoint.prg` › `BookAppt()` | `Application/Services/AppointmentService.cs` › `BookAsync` | `AppointmentServiceTests.Book_*` |
| **BR-19** | Completing a visit auto-posts its charge | `programs/appoint.prg` › `SetStatus()` | `Application/Services/AppointmentService.cs` › `SetStatusAsync` | `AppointmentServiceTests.Completing_visit_autoposts_charge` |
| **BR-20** | Cancellation fees: no-show $50, late (<24h) $25, else $0 | `programs/appoint.prg` › `CancelFee()` | `Domain/Rules/AppointmentRules.cs` › `CancellationFeeCalculator.Fee` | `CancellationFeeTests`, `AppointmentServiceTests.Cancel_*` |
| **BR-21** | Daily schedule: non-cancelled appts, ordered provider→time | `programs/reports.prg` › `RptDailySchedule()` | `Application/Services/ReportService.cs` › `DailyScheduleAsync` | (covered via service seed data) |
| **BR-22** | A/R aging: total open patient-responsible per bucket | `programs/reports.prg` › `RptAging()` | `Application/Services/ReportService.cs` › `AgingAsync` | `AgingCalculatorTests` (bucketing) |

## Rules intentionally NOT ported as-is

| Rule | Description | Disposition |
|------|-------------|-------------|
| **BR-23** | Hard-coded demo credentials `ADMIN`/`clinic` in `frmLogin.prg` | **Deliberately not carried forward.** Flagged in the assessment risk register; production must use a real identity provider (ASP.NET Core Identity / OIDC). The legacy anti-pattern is preserved in `legacy/` only to illustrate what discovery finds. |
| **BR-24** | Patients are soft-deleted (flag inactive), never hard-deleted | Represented by `Patient.Active`; the modern schema keeps the flag. A deactivate use-case is a trivial follow-on (not exposed in the POC UI). |

## Status-code mapping (lossless)

Single-character legacy codes ↔ modern enums via
`Domain/Enums/StatusCodes.cs`:

| Domain | Legacy → Modern |
|--------|-----------------|
| Appointment | `S`→Scheduled, `C`→Confirmed, `I`→InProgress, `D`→Completed, `X`→Cancelled, `N`→NoShow |
| Charge | `O`→Open, `P`→Paid |
| Sex | `M`→Male, `F`→Female, `X`→Other |
