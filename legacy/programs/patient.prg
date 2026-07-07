*==============================================================================
* Program....: PATIENT.PRG
* Purpose....: Patient-domain business logic (procedural). Called from the
*              patient maintenance form and from batch utilities.
* Business rules implemented here are tagged BR-xx for migration traceability.
*==============================================================================

*------------------------------------------------------------------------------
* FUNCTION NewMRN
* BR-01  Medical Record Number generation.
*        Format = "P" + 7-digit zero-padded sequence, sequence = max(existing)+1.
*        MRNs are never reused, even for deleted patients.
*------------------------------------------------------------------------------
FUNCTION NewMRN
    LOCAL lnMax, lnSeq, lcMrn, lnOldArea
    lnOldArea = SELECT()
    SELECT patient
    lnMax = 0
    SCAN
        lnSeq = VAL(SUBSTR(patient.mrn, 2))
        IF lnSeq > lnMax
            lnMax = lnSeq
        ENDIF
    ENDSCAN
    lcMrn = "P" + PADL(ALLTRIM(STR(lnMax + 1)), 7, "0")
    SELECT (lnOldArea)
    RETURN lcMrn
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION CalcAge
* BR-02  Age in completed years as of a reference date (default = today).
*        Birthday not yet reached this year => subtract one.
*------------------------------------------------------------------------------
FUNCTION CalcAge
    LPARAMETERS tdDob, tdAsOf
    LOCAL lnAge
    IF EMPTY(tdAsOf)
        tdAsOf = DATE()
    ENDIF
    lnAge = YEAR(tdAsOf) - YEAR(tdDob)
    IF MONTH(tdAsOf) < MONTH(tdDob) ;
            OR (MONTH(tdAsOf) = MONTH(tdDob) AND DAY(tdAsOf) < DAY(tdDob))
        lnAge = lnAge - 1
    ENDIF
    RETURN lnAge
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION IsSenior
* BR-03  Senior status = age >= 65. Drives billing discount (see billing.prg).
*------------------------------------------------------------------------------
FUNCTION IsSenior
    LPARAMETERS tdDob
    RETURN CalcAge(tdDob) >= 65
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION ValidPatient
* BR-04  Patient validation rules (all must pass before a row may be saved):
*          a) last name and first name required
*          b) DOB required, not in the future, patient younger than 130
*          c) sex in {M,F,X}
*          d) province is a valid 2-letter Canadian code
*          e) postal code matches ANA NAN pattern (Canadian format)
*          f) paycode must exist in PAYTYPE
* Returns .T. when valid; otherwise sets the PUBLIC gcLastError message.
*------------------------------------------------------------------------------
FUNCTION ValidPatient
    LPARAMETERS tcLast, tcFirst, tdDob, tcSex, tcProv, tcPostal, tcPay
    PUBLIC gcLastError
    gcLastError = ""

    IF EMPTY(tcLast) OR EMPTY(tcFirst)
        gcLastError = "Last name and first name are required."
        RETURN .F.
    ENDIF
    IF EMPTY(tdDob)
        gcLastError = "Date of birth is required."
        RETURN .F.
    ENDIF
    IF tdDob > DATE()
        gcLastError = "Date of birth cannot be in the future."
        RETURN .F.
    ENDIF
    IF CalcAge(tdDob) > 130
        gcLastError = "Date of birth is implausible (age > 130)."
        RETURN .F.
    ENDIF
    IF NOT (tcSex $ "MFX")
        gcLastError = "Sex must be M, F or X."
        RETURN .F.
    ENDIF
    IF NOT (UPPER(tcProv) $ "AB,BC,MB,NB,NL,NS,NT,NU,ON,PE,QC,SK,YT")
        gcLastError = "Invalid province code."
        RETURN .F.
    ENDIF
    IF NOT ValidPostal(tcPostal)
        gcLastError = "Postal code must be in A1A 1A1 format."
        RETURN .F.
    ENDIF
    IF NOT SEEK(PADR(tcPay, 4), "paytype", "paycode")
        gcLastError = "Unknown payer / coverage code."
        RETURN .F.
    ENDIF
    RETURN .T.
ENDFUNC

*------------------------------------------------------------------------------
* FUNCTION ValidPostal  -- Canadian postal code ANA NAN (space optional)
*------------------------------------------------------------------------------
FUNCTION ValidPostal
    LPARAMETERS tcPostal
    LOCAL lcP
    lcP = UPPER(CHRTRAN(ALLTRIM(tcPostal), " ", ""))
    IF LEN(lcP) <> 6
        RETURN .F.
    ENDIF
    RETURN ISALPHA(SUBSTR(lcP,1,1)) AND ISDIGIT(SUBSTR(lcP,2,1)) ;
       AND ISALPHA(SUBSTR(lcP,3,1)) AND ISDIGIT(SUBSTR(lcP,4,1)) ;
       AND ISALPHA(SUBSTR(lcP,5,1)) AND ISDIGIT(SUBSTR(lcP,6,1))
ENDFUNC

*------------------------------------------------------------------------------
* PROCEDURE SavePatient  -- INSERT/UPDATE with tight table coupling
* BR-05  New patients start with balance 0 and active = .T.; the created date
*        is stamped once and never changed on update.
*------------------------------------------------------------------------------
PROCEDURE SavePatient
    LPARAMETERS tcMrn, tcLast, tcFirst, tdDob, tcSex, tcPhone, ;
                tcAddr, tcCity, tcProv, tcPostal, tcPay
    LOCAL lcMrn
    IF NOT ValidPatient(tcLast, tcFirst, tdDob, tcSex, tcProv, tcPostal, tcPay)
        WAIT WINDOW gcLastError TIMEOUT 2
        RETURN .F.
    ENDIF
    SELECT patient
    IF EMPTY(tcMrn) OR NOT SEEK(PADR(tcMrn,8), "patient", "mrn")
        lcMrn = NewMRN()
        INSERT INTO patient ;
            (mrn, lastname, firstname, dob, sex, phone, addr1, city, prov, ;
             postal, paycode, balance, active, created) ;
            VALUES ;
            (lcMrn, tcLast, tcFirst, tdDob, tcSex, tcPhone, tcAddr, tcCity, ;
             UPPER(tcProv), UPPER(tcPostal), tcPay, 0.00, .T., DATE())
    ELSE
        REPLACE lastname WITH tcLast, firstname WITH tcFirst, dob WITH tdDob, ;
                sex WITH tcSex, phone WITH tcPhone, addr1 WITH tcAddr, ;
                city WITH tcCity, prov WITH UPPER(tcProv), ;
                postal WITH UPPER(tcPostal), paycode WITH tcPay IN patient
    ENDIF
    RETURN .T.
ENDPROC
