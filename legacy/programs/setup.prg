*==============================================================================
* Program....: SETUP.PRG
* Purpose....: One-time creation of the free DBF tables and their indexes.
*              This is the legacy "schema" -- there is no formal DDL, the shape
*              of the data lives inside CREATE TABLE calls scattered in code.
* Called by..: MAIN.PRG (first run) and by the DBA rebuild utility.
*==============================================================================
PROCEDURE setup

    SET DEFAULT TO (gcDataDir)

    * ---------------------------------------------------------------------
    * PROVIDER  -- referring / treating clinicians (NPI registry)
    * ---------------------------------------------------------------------
    CREATE TABLE data\provider FREE ;
        (npi        C(10), ;
         lastname   C(30), ;
         firstname  C(20), ;
         specialty  C(30), ;
         active     L, ;
         hiredate   D)
    INDEX ON npi TAG npi
    INDEX ON UPPER(lastname) TAG lname

    * ---------------------------------------------------------------------
    * PATIENT  -- demographics + running account balance (denormalized)
    * ---------------------------------------------------------------------
    CREATE TABLE data\patient FREE ;
        (mrn        C(8), ;
         lastname   C(30), ;
         firstname  C(20), ;
         dob        D, ;
         sex        C(1), ;
         phone      C(14), ;
         addr1      C(40), ;
         city       C(30), ;
         prov       C(2), ;
         postal     C(7), ;
         paycode    C(4), ;
         balance    N(10,2), ;
         active     L, ;
         created    D)
    INDEX ON mrn TAG mrn
    INDEX ON UPPER(lastname) TAG lname

    * ---------------------------------------------------------------------
    * APPOINT  -- scheduling with a status workflow enforced in code
    * ---------------------------------------------------------------------
    CREATE TABLE data\appoint FREE ;
        (apptid     C(10), ;
         mrn        C(8), ;
         npi        C(10), ;
         apptdate   D, ;
         apptime    C(5), ;
         duration   N(3,0), ;
         svccode    C(6), ;
         status     C(1), ;
         notes      M, ;
         created    T, ;
         updated    T)
    INDEX ON apptid TAG apptid
    INDEX ON mrn TAG mrn
    INDEX ON DTOS(apptdate) + npi TAG schedule

    * ---------------------------------------------------------------------
    * BILLING  -- one row per posted charge; patient responsibility here
    * ---------------------------------------------------------------------
    CREATE TABLE data\billing FREE ;
        (billid     C(10), ;
         mrn        C(8), ;
         apptid     C(10), ;
         svccode    C(6), ;
         billdate   D, ;
         basefee    N(10,2), ;
         insadj     N(10,2), ;
         inspaid    N(10,2), ;
         tax        N(10,2), ;
         patresp    N(10,2), ;
         status     C(1), ;
         posted     L)
    INDEX ON billid TAG billid
    INDEX ON mrn TAG mrn

    * ---------------------------------------------------------------------
    * SVCCODE  -- billable services (fee schedule, taxable flag)
    * ---------------------------------------------------------------------
    CREATE TABLE data\svccode FREE ;
        (code       C(6), ;
         descrip    C(40), ;
         basefee    N(10,2), ;
         taxable    L, ;
         specialty  C(30))
    INDEX ON code TAG code

    * ---------------------------------------------------------------------
    * PAYTYPE  -- payer / coverage plan reference
    * ---------------------------------------------------------------------
    CREATE TABLE data\paytype FREE ;
        (paycode    C(4), ;
         payname    C(40), ;
         inspct     N(6,2), ;    && % of allowed the payer covers
         isprovince L)           && provincial health plan (e.g. OHIP/RAMQ)
    INDEX ON paycode TAG paycode

    CLOSE TABLES ALL
    WAIT WINDOW "Schema created." TIMEOUT 1
ENDPROC
