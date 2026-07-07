*==============================================================================
* Program....: BILLING.PRG
* Purpose....: Charge calculation, posting, and A/R aging. This is the module
*              with the densest business logic and the highest migration risk.
* Traceability tags: BR-xx.
*==============================================================================

#DEFINE TAX_RATE   0.13        && BR-08 harmonized sales tax (Ontario HST 13%)
#DEFINE SENIOR_PCT 0.10        && BR-07 senior discount 10%

*------------------------------------------------------------------------------
* FUNCTION CalcCharge
* Computes a full charge breakdown for one service on one patient.
* Inputs : tcMrn (patient), tcSvc (service code)
* Returns: an array-like set of PUBLIC vars via reference is avoided; instead a
*          delimited string "basefee|discount|insadj|inspaid|tax|patresp".
*
* Rules, applied IN THIS ORDER (order matters -- see .NET port):
*   BR-06  Base fee comes from the SVCCODE fee schedule.
*   BR-07  Senior discount: if patient age >= 65, reduce base fee by 10%.
*   BR-09  Insurance adjustment/payment: payer covers inspct% of the
*          *discounted* fee. Provincial plans (isprovince=.T.) cover the
*          service in full (100%) when the service specialty is not cosmetic.
*   BR-08  Tax: taxable services are taxed at 13% on the patient-responsible
*          portion only (post-insurance). Provincial-covered lines are tax
*          exempt.
*   BR-10  Patient responsibility = discountedfee - inspaid + tax, floored at 0.
*------------------------------------------------------------------------------
FUNCTION CalcCharge
    LPARAMETERS tcMrn, tcSvc
    LOCAL lnBase, lnDisc, lnDiscFee, lnInsPct, lnInsAdj, lnInsPaid, ;
          lnTax, lnPatResp, llTaxable, llProvince, lcSpec, lnOld
    lnOld = SELECT()

    * -- look up the service (fee schedule) --
    IF NOT SEEK(PADR(tcSvc,6), "svccode", "code")
        SELECT (lnOld)
        RETURN "0|0|0|0|0|0"
    ENDIF
    lnBase    = svccode.basefee
    llTaxable = svccode.taxable
    lcSpec    = ALLTRIM(UPPER(svccode.specialty))

    * -- look up the patient + payer --
    IF NOT SEEK(PADR(tcMrn,8), "patient", "mrn")
        SELECT (lnOld)
        RETURN "0|0|0|0|0|0"
    ENDIF
    llProvince = .F.
    lnInsPct   = 0
    IF SEEK(PADR(patient.paycode,4), "paytype", "paycode")
        lnInsPct   = paytype.inspct / 100
        llProvince = paytype.isprovince
    ENDIF

    * BR-07 senior discount
    lnDisc = 0.00
    IF IsSenior(patient.dob)
        lnDisc = ROUND(lnBase * SENIOR_PCT, 2)
    ENDIF
    lnDiscFee = lnBase - lnDisc

    * BR-09 insurance
    IF llProvince AND lcSpec <> "COSMETIC"
        lnInsPaid = lnDiscFee            && provincial plan pays 100%
    ELSE
        lnInsPaid = ROUND(lnDiscFee * lnInsPct, 2)
    ENDIF
    lnInsAdj = lnInsPaid                 && adjustment tracked = payer paid

    * BR-08 tax on the patient-responsible portion only
    lnTax = 0.00
    IF llTaxable AND NOT (llProvince AND lcSpec <> "COSMETIC")
        lnTax = ROUND((lnDiscFee - lnInsPaid) * TAX_RATE, 2)
    ENDIF

    * BR-10 patient responsibility, floored at 0
    lnPatResp = lnDiscFee - lnInsPaid + lnTax
    IF lnPatResp < 0
        lnPatResp = 0.00
    ENDIF

    SELECT (lnOld)
    RETURN TRANSFORM(lnBase)  + "|" + TRANSFORM(lnDisc) + "|" + ;
           TRANSFORM(lnInsAdj) + "|" + TRANSFORM(lnInsPaid) + "|" + ;
           TRANSFORM(lnTax)  + "|" + TRANSFORM(lnPatResp)
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION NewBillId  -- BR-11 "B" + 9-digit sequence
*------------------------------------------------------------------------------
FUNCTION NewBillId
    LOCAL lnMax, lnOld
    lnOld = SELECT()
    SELECT billing
    lnMax = 0
    SCAN
        IF VAL(SUBSTR(billing.billid,2)) > lnMax
            lnMax = VAL(SUBSTR(billing.billid,2))
        ENDIF
    ENDSCAN
    SELECT (lnOld)
    RETURN "B" + PADL(ALLTRIM(STR(lnMax+1)), 9, "0")
ENDFUNC

*------------------------------------------------------------------------------
* PROCEDURE PostBill
* BR-12  Posting a charge writes a BILLING row (status "O"=open, posted=.T.)
*        and ADDS the patient-responsible amount to PATIENT.BALANCE in the same
*        logical transaction. Double-posting the same appointment+service is
*        blocked.
*------------------------------------------------------------------------------
PROCEDURE PostBill
    LPARAMETERS tcMrn, tcApptId, tcSvc
    LOCAL lcParts, lnBase, lnInsAdj, lnInsPaid, lnTax, lnPat, lcBill
    LOCAL ARRAY laP[6]

    * duplicate guard
    SELECT billing
    LOCATE FOR mrn = PADR(tcMrn,8) AND apptid = PADR(tcApptId,10) ;
        AND svccode = PADR(tcSvc,6) AND posted
    IF FOUND()
        WAIT WINDOW "Charge already posted for this visit/service." TIMEOUT 2
        RETURN .F.
    ENDIF

    lcParts = CalcCharge(tcMrn, tcSvc)
    ALINES(laP, lcParts, 1, "|")
    lnBase    = VAL(laP[1])
    lnInsAdj  = VAL(laP[3])
    lnInsPaid = VAL(laP[4])
    lnTax     = VAL(laP[5])
    lnPat     = VAL(laP[6])

    lcBill = NewBillId()
    INSERT INTO billing ;
        (billid, mrn, apptid, svccode, billdate, basefee, insadj, inspaid, ;
         tax, patresp, status, posted) ;
        VALUES ;
        (lcBill, tcMrn, tcApptId, tcSvc, DATE(), lnBase, lnInsAdj, lnInsPaid, ;
         lnTax, lnPat, "O", .T.)

    * running balance on the patient row (denormalized A/R)
    IF SEEK(PADR(tcMrn,8), "patient", "mrn")
        REPLACE balance WITH patient.balance + lnPat IN patient
    ENDIF
    RETURN .T.
ENDPROC

*------------------------------------------------------------------------------
* PROCEDURE ApplyPayment
* BR-13  A payment reduces the oldest open charges first (FIFO) and reduces the
*        patient running balance. Fully paid charges flip status to "P".
*------------------------------------------------------------------------------
PROCEDURE ApplyPayment
    LPARAMETERS tcMrn, tnAmount
    LOCAL lnRemain
    lnRemain = tnAmount
    SELECT billing
    SET ORDER TO billid
    SCAN FOR mrn = PADR(tcMrn,8) AND status = "O" AND lnRemain > 0
        IF billing.patresp <= lnRemain
            lnRemain = lnRemain - billing.patresp
            REPLACE status WITH "P" IN billing
        ELSE
            REPLACE patresp WITH billing.patresp - lnRemain IN billing
            lnRemain = 0
        ENDIF
    ENDSCAN
    IF SEEK(PADR(tcMrn,8), "patient", "mrn")
        REPLACE balance WITH MAX(patient.balance - tnAmount, 0) IN patient
    ENDIF
    RETURN tnAmount - lnRemain     && amount actually applied
ENDPROC

*------------------------------------------------------------------------------
* FUNCTION AgingBucket
* BR-14  A/R aging bucket for an open charge as of today:
*        0-30 -> "CURRENT", 31-60 -> "30", 61-90 -> "60", 91+ -> "90+".
*------------------------------------------------------------------------------
FUNCTION AgingBucket
    LPARAMETERS tdBillDate, tdAsOf
    LOCAL lnDays
    IF EMPTY(tdAsOf)
        tdAsOf = DATE()
    ENDIF
    lnDays = tdAsOf - tdBillDate
    DO CASE
        CASE lnDays <= 30
            RETURN "CURRENT"
        CASE lnDays <= 60
            RETURN "30"
        CASE lnDays <= 90
            RETURN "60"
        OTHERWISE
            RETURN "90+"
    ENDCASE
ENDFUNC
