*==============================================================================
* Program....: APPOINT.PRG
* Purpose....: Appointment scheduling business logic and the status workflow.
* Traceability tags: BR-xx.
*==============================================================================

*------------------------------------------------------------------------------
* Appointment status codes (single char, stored in APPOINT.STATUS):
*   S = Scheduled   C = Confirmed   I = In-Progress
*   D = Done/Completed   X = Cancelled   N = No-Show
* BR-15  Legal status transitions (anything else is rejected):
*   S -> C, S -> X, S -> N
*   C -> I, C -> X, C -> N
*   I -> D
*   (D, X, N are terminal)
*------------------------------------------------------------------------------

*------------------------------------------------------------------------------
* FUNCTION NewApptId  -- BR-16 "A" + 9-digit sequence
*------------------------------------------------------------------------------
FUNCTION NewApptId
    LOCAL lnMax, lnOld
    lnOld = SELECT()
    SELECT appoint
    lnMax = 0
    SCAN
        IF VAL(SUBSTR(appoint.apptid,2)) > lnMax
            lnMax = VAL(SUBSTR(appoint.apptid,2))
        ENDIF
    ENDSCAN
    SELECT (lnOld)
    RETURN "A" + PADL(ALLTRIM(STR(lnMax+1)), 9, "0")
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION CanTransition  -- BR-15 enforce the workflow
*------------------------------------------------------------------------------
FUNCTION CanTransition
    LPARAMETERS tcFrom, tcTo
    LOCAL lcFrom, lcTo
    lcFrom = UPPER(tcFrom)
    lcTo   = UPPER(tcTo)
    DO CASE
        CASE lcFrom = "S"
            RETURN lcTo $ "CXN"
        CASE lcFrom = "C"
            RETURN lcTo $ "IXN"
        CASE lcFrom = "I"
            RETURN lcTo = "D"
        OTHERWISE
            RETURN .F.        && D, X, N terminal
    ENDCASE
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION SlotFree
* BR-17  A provider may not be double-booked: no other non-cancelled/no-show
*        appointment for the same NPI may overlap the [start, start+duration)
*        window. Times are HH:MM 24h strings; duration is minutes.
*------------------------------------------------------------------------------
FUNCTION SlotFree
    LPARAMETERS tcNpi, tdDate, tcTime, tnDuration, tcExceptId
    LOCAL lnStart, lnEnd, lnOStart, lnOEnd, llFree, lnOld
    lnStart = MinutesOfDay(tcTime)
    lnEnd   = lnStart + tnDuration
    llFree  = .T.
    lnOld   = SELECT()
    SELECT appoint
    SCAN FOR npi = PADR(tcNpi,10) AND apptdate = tdDate ;
            AND NOT (status $ "XN") AND apptid <> PADR(tcExceptId,10)
        lnOStart = MinutesOfDay(appoint.apptime)
        lnOEnd   = lnOStart + appoint.duration
        IF lnStart < lnOEnd AND lnOStart < lnEnd     && overlap test
            llFree = .F.
            EXIT
        ENDIF
    ENDSCAN
    SELECT (lnOld)
    RETURN llFree
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION MinutesOfDay  -- helper: "HH:MM" -> minutes since midnight
*------------------------------------------------------------------------------
FUNCTION MinutesOfDay
    LPARAMETERS tcTime
    RETURN VAL(LEFT(tcTime,2)) * 60 + VAL(RIGHT(tcTime,2))
ENDFUNC

*------------------------------------------------------------------------------
* PROCEDURE BookAppt
* BR-18  Booking requires: valid patient, active provider, provider specialty
*        must match the service's specialty, and the slot must be free.
*        New appointments start in status "S".
*------------------------------------------------------------------------------
PROCEDURE BookAppt
    LPARAMETERS tcMrn, tcNpi, tdDate, tcTime, tnDur, tcSvc
    PUBLIC gcLastError
    gcLastError = ""
    LOCAL lcId

    IF NOT SEEK(PADR(tcMrn,8), "patient", "mrn")
        gcLastError = "Unknown patient."
        RETURN ""
    ENDIF
    IF NOT SEEK(PADR(tcNpi,10), "provider", "npi") OR NOT provider.active
        gcLastError = "Unknown or inactive provider."
        RETURN ""
    ENDIF
    IF NOT SEEK(PADR(tcSvc,6), "svccode", "code")
        gcLastError = "Unknown service code."
        RETURN ""
    ENDIF
    IF ALLTRIM(UPPER(provider.specialty)) <> ALLTRIM(UPPER(svccode.specialty))
        gcLastError = "Provider specialty does not match the service."
        RETURN ""
    ENDIF
    IF NOT SlotFree(tcNpi, tdDate, tcTime, tnDur, "")
        gcLastError = "Provider is already booked for that time."
        RETURN ""
    ENDIF

    lcId = NewApptId()
    INSERT INTO appoint ;
        (apptid, mrn, npi, apptdate, apptime, duration, svccode, status, ;
         notes, created, updated) ;
        VALUES ;
        (lcId, tcMrn, tcNpi, tdDate, tcTime, tnDur, tcSvc, "S", ;
         "", DATETIME(), DATETIME())
    RETURN lcId
ENDPROC

*------------------------------------------------------------------------------
* PROCEDURE SetStatus
* BR-19  Completing a visit (status -> "D") auto-posts the appointment's
*        service charge (see billing.PostBill). Illegal transitions are
*        rejected via CanTransition.
*------------------------------------------------------------------------------
PROCEDURE SetStatus
    LPARAMETERS tcApptId, tcNew
    PUBLIC gcLastError
    gcLastError = ""
    IF NOT SEEK(PADR(tcApptId,10), "appoint", "apptid")
        gcLastError = "Appointment not found."
        RETURN .F.
    ENDIF
    IF NOT CanTransition(appoint.status, tcNew)
        gcLastError = "Illegal status change " + appoint.status + "->" + tcNew
        RETURN .F.
    ENDIF
    REPLACE status WITH UPPER(tcNew), updated WITH DATETIME() IN appoint
    IF UPPER(tcNew) = "D"
        DO PostBill WITH appoint.mrn, appoint.apptid, appoint.svccode
    ENDIF
    RETURN .T.
ENDPROC

*------------------------------------------------------------------------------
* FUNCTION CancelFee
* BR-20  Cancelling within 24h of the appointment start incurs a $25 late fee;
*        no-shows incur a $50 fee. Earlier cancellations are free.
*------------------------------------------------------------------------------
FUNCTION CancelFee
    LPARAMETERS tcApptId, tcReason, ttNow
    LOCAL ltStart, lnHours, lnFee
    IF EMPTY(ttNow)
        ttNow = DATETIME()
    ENDIF
    IF NOT SEEK(PADR(tcApptId,10), "appoint", "apptid")
        RETURN 0
    ENDIF
    ltStart = DTOT(appoint.apptdate) + ;
              (MinutesOfDay(appoint.apptime) * 60)
    lnHours = (ltStart - ttNow) / 3600
    DO CASE
        CASE UPPER(tcReason) = "NOSHOW"
            lnFee = 50.00
        CASE lnHours < 24
            lnFee = 25.00
        OTHERWISE
            lnFee = 0.00
    ENDCASE
    RETURN lnFee
ENDFUNC
