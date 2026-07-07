*==============================================================================
* Program....: MAIN.PRG
* System.....: HealthFox Back-Office (Clinic Administration System)
* Purpose....: Application entry point. Sets the FoxPro environment, opens the
*              data dictionary (free tables), and launches the main menu.
* Author.....: Legacy Systems Group (circa 2003, maintained through 2019)
* Notes......: This is intentionally written in the tightly-coupled, procedural
*              Visual FoxPro 9.0 style typical of long-lived healthcare
*              back-office applications. UI, data access and business logic are
*              interleaved -- exactly the pattern the .NET migration untangles.
*==============================================================================

* ---- Environment (typical legacy SET soup) --------------------------------
SET TALK OFF
SET STATUS BAR OFF
SET NOTIFY OFF
SET SAFETY OFF
SET EXCLUSIVE OFF
SET DELETED ON
SET EXACT OFF
SET CENTURY ON
SET DATE TO YMD
SET MULTILOCKS ON
SET REPROCESS TO 5
SET DECIMALS TO 2
SET NEAR OFF

PUBLIC gcDataDir, gcAppName, gcUser, gnLoggedIn, gcSessionId
gcAppName  = "HealthFox Back-Office v4.2"
gcDataDir  = FULLPATH("data\") && free-table data directory
gcUser     = "ADMIN"
gnLoggedIn = .F.
gcSessionId = SYS(2015)

* ---- Make sure the data directory exists / is initialized -----------------
IF NOT FILE(gcDataDir + "patient.dbf")
    WAIT WINDOW "Data tables not found. Running one-time SETUP..." TIMEOUT 2
    DO setup     && creates the empty DBFs + indexes
    DO gendata   && loads synthetic demo data
ENDIF

* ---- Open the core tables in shared mode ----------------------------------
DO opentabs

* ---- Simple sign-on gate --------------------------------------------------
DO FORM forms\frmLogin.prg TO gnLoggedIn
IF NOT gnLoggedIn
    DO closetabs
    WAIT WINDOW "Sign-on cancelled. Exiting." TIMEOUT 1
    RETURN
ENDIF

* ---- Launch the menu / event loop -----------------------------------------
DO menus\mainmenu.mpr
READ EVENTS      && FoxPro event loop; CLEAR EVENTS in the Exit bar

* ---- Teardown -------------------------------------------------------------
DO closetabs
WAIT WINDOW "Thank you for using " + gcAppName TIMEOUT 1
RETURN


*==============================================================================
* PROCEDURE opentabs  -- open all tables + set relations (data-residency here)
*==============================================================================
PROCEDURE opentabs
    SET DEFAULT TO (gcDataDir)
    IF USED("patient")
        RETURN
    ENDIF
    USE data\provider  IN 0 SHARED ORDER npi
    USE data\patient   IN 0 SHARED ORDER mrn
    USE data\appoint   IN 0 SHARED ORDER apptid
    USE data\billing   IN 0 SHARED ORDER billid
    USE data\svccode   IN 0 SHARED ORDER code
    USE data\paytype   IN 0 SHARED ORDER paycode

    * Relations exploited all over the UI code (tight coupling)
    SELECT appoint
    SET RELATION TO mrn INTO patient ADDITIVE
    SET RELATION TO npi INTO provider ADDITIVE
    SELECT billing
    SET RELATION TO mrn INTO patient ADDITIVE
    SET RELATION TO svccode INTO svccode ADDITIVE
ENDPROC


*==============================================================================
* PROCEDURE closetabs
*==============================================================================
PROCEDURE closetabs
    IF USED("appoint")
        SELECT appoint
        SET RELATION TO
    ENDIF
    IF USED("billing")
        SELECT billing
        SET RELATION TO
    ENDIF
    CLOSE DATABASES ALL
ENDPROC
