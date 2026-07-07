# Legacy System — HealthFox Back-Office (Visual FoxPro 9.0)

This directory contains the **representative legacy application** used as the
migration source. It is written in the tightly-coupled, procedural Visual
FoxPro style typical of long-lived healthcare back-office systems, and it
intentionally exhibits the patterns that make FoxPro modernization hard:

- procedural `.prg` business logic with global state (`PUBLIC` variables),
- UI event handlers that contain business rules (see `forms/frmLogin.prg`),
- direct work-area / cursor manipulation (`SEEK`, `SCAN`, `REPLACE`, `SET RELATION`),
- free DBF tables with no formal DDL (the schema lives inside `CREATE TABLE` calls),
- `.FRX` reports bound to ad-hoc cursors,
- a `.MPR` menu wiring it all together.

> **Synthetic data only.** No real patient data is used anywhere.

## Layout

| Path | What it is |
|------|------------|
| `main.prg` | Application entry point: SET environment, open tables, sign-on, menu, `READ EVENTS`. |
| `menus/mainmenu.mpr` | Menu bar and command bindings. |
| `forms/frmLogin.prg` | Sign-on screen (`frmLogin.scx`). |
| `forms/frmPatient.prg` | Patient maintenance (`frmPatient.scx`). |
| `forms/frmAppoint.prg` | Appointment scheduling (`frmAppoint.scx`). |
| `forms/frmBilling.prg` | Charges & payments (`frmBilling.scx`). |
| `forms/frmReports.prg` | Report launcher (`frmReports.scx`). |
| `programs/setup.prg` | Creates the DBF tables + indexes (the de-facto schema). |
| `programs/gendata.prg` | Loads synthetic demo data. |
| `programs/patient.prg` | Patient domain logic (MRN, age, validation, save). |
| `programs/appoint.prg` | Scheduling, status workflow, slot/overlap checks, fees. |
| `programs/billing.prg` | Charge calculation, posting, payments, A/R aging. |
| `programs/reports.prg` | Report cursor builders. |
| `reports/*.frx.txt` | Text descriptions of the binary `.FRX` report layouts. |
| `data/*.dbf`, `data/*.fpt` | Synthetic DBF tables (binary, VFP format). |
| `data/generate_dbf.py` | Portable generator that (re)creates the DBFs. |

## Forms as `.prg`

Real VFP forms are binary `.scx`/`.sct` pairs that can't be read in a diff. To
keep the source reviewable, each form is provided as an equivalent
`DEFINE CLASS ... AS Form` program — this is valid VFP and preserves the exact
control layout and event code that the binary form would contain.

## Regenerating the data

Visual FoxPro is Windows-only. On any platform you can regenerate the binary
DBFs (identical shape and values to what `setup.prg` + `gendata.prg` produce)
with:

```bash
pip install dbf
python legacy/data/generate_dbf.py
```

## Business rules (traceability anchors)

Every business rule is tagged `BR-xx` in the source and carried through to
`../MIGRATION_ASSESSMENT.md` and the .NET code. Examples: `BR-01` MRN format,
`BR-07` senior discount, `BR-09` provincial vs private insurance, `BR-15`
appointment status workflow, `BR-20` late-cancellation fees.
