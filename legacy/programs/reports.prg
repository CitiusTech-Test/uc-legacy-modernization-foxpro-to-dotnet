*==============================================================================
* Program....: REPORTS.PRG
* Purpose....: Report generation. Builds cursors that the .FRX report forms
*              (see legacy\reports\) bind to. Also a plain-text "print to file"
*              path used by the nightly batch.
* Traceability tags: BR-xx.
*==============================================================================

*------------------------------------------------------------------------------
* PROCEDURE RptDailySchedule
* BR-21  Daily schedule report: all non-cancelled appointments for a given date
*        ordered by provider then time, with patient name resolved.
*------------------------------------------------------------------------------
PROCEDURE RptDailySchedule
    LPARAMETERS tdDate, tcOutFile
    LOCAL lnHandle
    SELECT appoint.apptime, provider.lastname AS provlast, ;
           patient.lastname AS ptlast, patient.firstname AS ptfirst, ;
           appoint.svccode, appoint.status ;
        FROM appoint ;
        JOIN provider ON appoint.npi = provider.npi ;
        JOIN patient  ON appoint.mrn = patient.mrn ;
        WHERE appoint.apptdate = tdDate AND NOT (appoint.status $ "X") ;
        ORDER BY provider.lastname, appoint.apptime ;
        INTO CURSOR csrSched

    IF NOT EMPTY(tcOutFile)
        lnHandle = FCREATE(tcOutFile)
        FPUTS(lnHandle, "DAILY SCHEDULE - " + DTOC(tdDate))
        FPUTS(lnHandle, REPLICATE("=", 60))
        SELECT csrSched
        SCAN
            FPUTS(lnHandle, csrSched.apptime + "  Dr. " + ;
                  ALLTRIM(csrSched.provlast) + "  " + ;
                  ALLTRIM(csrSched.ptlast) + ", " + ALLTRIM(csrSched.ptfirst) + ;
                  "  [" + ALLTRIM(csrSched.svccode) + "] " + csrSched.status)
        ENDSCAN
        FCLOSE(lnHandle)
    ENDIF
    RETURN
ENDPROC

*------------------------------------------------------------------------------
* PROCEDURE RptAging
* BR-22  A/R aging summary: total open patient-responsible dollars per aging
*        bucket (uses billing.AgingBucket). One row per bucket.
*------------------------------------------------------------------------------
PROCEDURE RptAging
    LPARAMETERS tdAsOf
    LOCAL lnOld
    IF EMPTY(tdAsOf)
        tdAsOf = DATE()
    ENDIF
    lnOld = SELECT()
    CREATE CURSOR csrAging (bucket C(8), total N(12,2))
    INSERT INTO csrAging VALUES ("CURRENT", 0)
    INSERT INTO csrAging VALUES ("30", 0)
    INSERT INTO csrAging VALUES ("60", 0)
    INSERT INTO csrAging VALUES ("90+", 0)

    SELECT billing
    SCAN FOR status = "O"
        LOCAL lcB
        lcB = AgingBucket(billing.billdate, tdAsOf)
        SELECT csrAging
        LOCATE FOR bucket = PADR(lcB, 8)
        IF FOUND()
            REPLACE total WITH csrAging.total + billing.patresp
        ENDIF
        SELECT billing
    ENDSCAN
    SELECT (lnOld)
    RETURN
ENDPROC
