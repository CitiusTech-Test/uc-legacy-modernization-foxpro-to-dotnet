#!/usr/bin/env python3
"""Portable synthetic-data generator for the HealthFox legacy tables.

Visual FoxPro is Windows-only, so this script reproduces exactly what
``legacy/programs/setup.prg`` + ``gendata.prg`` would create: real, binary
``.dbf`` files (VFP format) populated with SYNTHETIC data. It is the input the
.NET ``DbfMigrator`` reads. No real patient data is used.

The billing/appointment values are computed with the SAME business rules the
FoxPro code applies (BR-06..BR-20), so the DBFs are internally consistent.

Usage:
    python generate_dbf.py [output_dir]     # default: alongside this file
"""
from __future__ import annotations

import datetime as dt
import os
import sys

import dbf

TAX_RATE = 0.13     # BR-08
SENIOR_PCT = 0.10   # BR-07

TODAY = dt.date.today()


def calc_age(dob: dt.date, as_of: dt.date | None = None) -> int:
    """BR-02 completed years."""
    as_of = as_of or TODAY
    age = as_of.year - dob.year
    if (as_of.month, as_of.day) < (dob.month, dob.day):
        age -= 1
    return age


def calc_charge(dob: dt.date, ins_pct: float, is_province: bool,
                base: float, taxable: bool, specialty: str):
    """Return (base, disc, ins_adj, ins_paid, tax, pat_resp). Mirrors BR-06..BR-10."""
    disc = round(base * SENIOR_PCT, 2) if calc_age(dob) >= 65 else 0.0  # BR-07
    disc_fee = round(base - disc, 2)
    provincial_covered = is_province and specialty.upper() != "COSMETIC"  # BR-09
    if provincial_covered:
        ins_paid = disc_fee
    else:
        ins_paid = round(disc_fee * ins_pct, 2)
    tax = 0.0
    if taxable and not provincial_covered:                                # BR-08
        tax = round((disc_fee - ins_paid) * TAX_RATE, 2)
    pat_resp = max(round(disc_fee - ins_paid + tax, 2), 0.0)              # BR-10
    return base, disc, ins_paid, ins_paid, tax, pat_resp


def create(path: str, spec: str) -> dbf.Table:
    if os.path.exists(path):
        os.remove(path)
    t = dbf.Table(path, spec, dbf_type="vfp", codepage="cp1252")
    t.open(dbf.READ_WRITE)
    return t


def main() -> None:
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.abspath(__file__))
    os.makedirs(out, exist_ok=True)
    p = lambda name: os.path.join(out, name)

    # ---- paytype -----------------------------------------------------------
    paytype = create(p("paytype.dbf"),
                     "paycode C(4); payname C(40); inspct N(6,2); isprovince L")
    payers = [
        ("OHIP", "Ontario Health Insurance Plan", 100.00, True),
        ("RAMQ", "Regie assurance maladie Quebec", 100.00, True),
        ("SUNL", "Sun Life Private Plan", 80.00, False),
        ("MANU", "Manulife Extended Health", 70.00, False),
        ("SELF", "Self-Pay / Uninsured", 0.00, False),
    ]
    for row in payers:
        paytype.append(row)
    pay_lookup = {r[0]: (r[2] / 100.0, r[3]) for r in payers}
    paytype.close()

    # ---- svccode -----------------------------------------------------------
    svccode = create(p("svccode.dbf"),
                     "code C(6); descrip C(40); basefee N(10,2); taxable L; specialty C(30)")
    services = [
        ("OFFICE", "Office Visit - General", 85.00, False, "Family Medicine"),
        ("CONSUL", "Specialist Consultation", 220.00, False, "Cardiology"),
        ("XRAY", "Diagnostic X-Ray", 140.00, True, "Radiology"),
        ("PHYSIO", "Physiotherapy Session", 95.00, True, "Physiotherapy"),
        ("DERMA", "Cosmetic Dermatology", 300.00, True, "Cosmetic"),
        ("BLOOD", "Blood Panel", 60.00, False, "Laboratory"),
    ]
    for row in services:
        svccode.append(row)
    svc_lookup = {r[0]: (r[2], r[3], r[4]) for r in services}
    svccode.close()

    # ---- provider ----------------------------------------------------------
    provider = create(p("provider.dbf"),
                      "npi C(10); lastname C(30); firstname C(20); specialty C(30); active L; hiredate D")
    providers = [
        ("1000000001", "Tremblay", "Marie", "Family Medicine", True, dt.date(2010, 6, 1)),
        ("1000000002", "Nguyen", "David", "Cardiology", True, dt.date(2013, 9, 15)),
        ("1000000003", "Patel", "Anita", "Radiology", True, dt.date(2016, 1, 20)),
        ("1000000004", "Okafor", "Samuel", "Physiotherapy", True, dt.date(2018, 3, 10)),
        ("1000000005", "Roy", "Claire", "Cosmetic", False, dt.date(2009, 11, 5)),
    ]
    for row in providers:
        provider.append(row)
    provider.close()

    # ---- patient -----------------------------------------------------------
    patient = create(p("patient.dbf"),
                     "mrn C(8); lastname C(30); firstname C(20); dob D; sex C(1); "
                     "phone C(14); addr1 C(40); city C(30); prov C(2); postal C(7); "
                     "paycode C(4); balance N(10,2); active L; created D")
    patients = [
        ("Smith", "John", dt.date(1948, 2, 11), "M", "OHIP"),
        ("Gagnon", "Lucie", dt.date(1972, 7, 30), "F", "RAMQ"),
        ("Brown", "Michael", dt.date(1990, 12, 5), "M", "SUNL"),
        ("Wilson", "Emma", dt.date(1985, 5, 22), "F", "MANU"),
        ("Chen", "Wei", dt.date(2001, 9, 14), "X", "SELF"),
        ("Martin", "Robert", dt.date(1955, 3, 3), "M", "OHIP"),
        ("Leblanc", "Sophie", dt.date(1968, 11, 27), "F", "RAMQ"),
        ("Kim", "Grace", dt.date(1995, 8, 8), "F", "SUNL"),
    ]
    mrn_of = {}
    balances = {}
    for i, (last, first, dob, sex, pay) in enumerate(patients, start=1):
        mrn = "P" + str(i).zfill(7)
        mrn_of[(last, first)] = (mrn, dob, pay)
        balances[mrn] = 0.0
        patient.append((mrn, last, first, dob, sex, "416-555-0100", "1 Main St",
                        "Toronto", "ON", "M5V 2T6", pay, 0.00, True, TODAY))

    # ---- appoint + billing (apply the workflow / auto-post on complete) -----
    appoint = create(p("appoint.dbf"),
                     "apptid C(10); mrn C(8); npi C(10); apptdate D; apptime C(5); "
                     "duration N(3,0); svccode C(6); status C(1); notes M; created T; updated T")
    billing = create(p("billing.dbf"),
                     "billid C(10); mrn C(8); apptid C(10); svccode C(6); billdate D; "
                     "basefee N(10,2); insadj N(10,2); inspaid N(10,2); tax N(10,2); "
                     "patresp N(10,2); status C(1); posted L")

    now = dbf.DateTime(dt.datetime.now())

    def book(idx, mrn, npi, date, time, dur, svc, status):
        appoint.append(("A" + str(idx).zfill(9), mrn, npi, date, time, dur, svc,
                        status, "", now, now))

    def post(bidx, mrn, apptid, svc, bill_date):
        base, taxable, specialty = svc_lookup[svc]
        # find payer for this patient
        pay = next(pc for (mrn_v, dob_v, pc) in mrn_of.values() if mrn_v == mrn)
        dob = next(dob_v for (mrn_v, dob_v, pc) in mrn_of.values() if mrn_v == mrn)
        ins_pct, is_prov = pay_lookup[pay]
        b, disc, ins_adj, ins_paid, tax, pat = calc_charge(
            dob, ins_pct, is_prov, base, taxable, specialty)
        billing.append(("B" + str(bidx).zfill(9), mrn, apptid, svc, bill_date,
                        b, ins_adj, ins_paid, tax, pat, "O", True))
        balances[mrn] = round(balances[mrn] + pat, 2)

    # future / scheduled
    book(1, "P0000001", "1000000001", TODAY + dt.timedelta(days=1), "09:00", 20, "OFFICE", "S")
    book(2, "P0000002", "1000000002", TODAY + dt.timedelta(days=1), "10:30", 30, "CONSUL", "S")
    book(3, "P0000003", "1000000003", TODAY + dt.timedelta(days=2), "14:00", 15, "XRAY", "S")
    # completed (aged) -> post charges
    book(4, "P0000006", "1000000001", TODAY - dt.timedelta(days=40), "11:00", 20, "OFFICE", "D")
    post(1, "P0000006", "A000000004", "OFFICE", TODAY - dt.timedelta(days=40))
    book(5, "P0000003", "1000000004", TODAY - dt.timedelta(days=70), "13:00", 45, "PHYSIO", "D")
    post(2, "P0000003", "A000000005", "PHYSIO", TODAY - dt.timedelta(days=70))

    appoint.close()
    billing.close()

    # ---- write back computed patient balances ------------------------------
    patient = dbf.Table(p("patient.dbf")); patient.open(dbf.READ_WRITE)
    for rec in patient:
        with rec as r:
            r.balance = balances.get(r.mrn.strip(), 0.0)
    patient.close()

    print("Generated synthetic DBFs in:", out)
    for f in ("paytype", "svccode", "provider", "patient", "appoint", "billing"):
        print("  -", f + ".dbf")


if __name__ == "__main__":
    main()
