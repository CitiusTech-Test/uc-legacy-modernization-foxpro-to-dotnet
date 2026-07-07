*==============================================================================
* Program....: GENDATA.PRG
* Purpose....: Populate the tables with SYNTHETIC demo data. No real patient
*              data is ever used. Deterministic where practical so the demo is
*              reproducible. Mirrors legacy\data\generate_dbf.py (portable).
*==============================================================================
PROCEDURE gendata
    SET DEFAULT TO (gcDataDir)
    DO opentabs

    * ---- reference: payers ------------------------------------------------
    SELECT paytype
    IF RECCOUNT() = 0
        INSERT INTO paytype VALUES ("OHIP", "Ontario Health Insurance Plan", 100.00, .T.)
        INSERT INTO paytype VALUES ("RAMQ", "Régie assurance maladie Québec", 100.00, .T.)
        INSERT INTO paytype VALUES ("SUNL", "Sun Life Private Plan",           80.00, .F.)
        INSERT INTO paytype VALUES ("MANU", "Manulife Extended Health",        70.00, .F.)
        INSERT INTO paytype VALUES ("SELF", "Self-Pay / Uninsured",             0.00, .F.)
    ENDIF

    * ---- reference: services (fee schedule) -------------------------------
    SELECT svccode
    IF RECCOUNT() = 0
        INSERT INTO svccode VALUES ("OFFICE", "Office Visit - General",       85.00, .F., "Family Medicine")
        INSERT INTO svccode VALUES ("CONSUL", "Specialist Consultation",     220.00, .F., "Cardiology")
        INSERT INTO svccode VALUES ("XRAY",   "Diagnostic X-Ray",            140.00, .T., "Radiology")
        INSERT INTO svccode VALUES ("PHYSIO", "Physiotherapy Session",        95.00, .T., "Physiotherapy")
        INSERT INTO svccode VALUES ("DERMA",  "Cosmetic Dermatology",        300.00, .T., "Cosmetic")
        INSERT INTO svccode VALUES ("BLOOD",  "Blood Panel",                  60.00, .F., "Laboratory")
    ENDIF

    * ---- providers --------------------------------------------------------
    SELECT provider
    IF RECCOUNT() = 0
        INSERT INTO provider VALUES ("1000000001", "Tremblay", "Marie",  "Family Medicine", .T., {^2010-06-01})
        INSERT INTO provider VALUES ("1000000002", "Nguyen",   "David",  "Cardiology",      .T., {^2013-09-15})
        INSERT INTO provider VALUES ("1000000003", "Patel",    "Anita",  "Radiology",       .T., {^2016-01-20})
        INSERT INTO provider VALUES ("1000000004", "Okafor",   "Samuel", "Physiotherapy",   .T., {^2018-03-10})
        INSERT INTO provider VALUES ("1000000005", "Roy",      "Claire", "Cosmetic",        .F., {^2009-11-05})
    ENDIF

    * ---- patients (synthetic) --------------------------------------------
    SELECT patient
    IF RECCOUNT() = 0
        DO AddPatient WITH "Smith",    "John",    {^1948-02-11}, "M", "OHIP"   && senior
        DO AddPatient WITH "Gagnon",   "Lucie",   {^1972-07-30}, "F", "RAMQ"
        DO AddPatient WITH "Brown",    "Michael", {^1990-12-05}, "M", "SUNL"
        DO AddPatient WITH "Wilson",   "Emma",    {^1985-05-22}, "F", "MANU"
        DO AddPatient WITH "Chen",     "Wei",     {^2001-09-14}, "X", "SELF"
        DO AddPatient WITH "Martin",   "Robert",  {^1955-03-03}, "M", "OHIP"   && senior
        DO AddPatient WITH "Leblanc",  "Sophie",  {^1968-11-27}, "F", "RAMQ"
        DO AddPatient WITH "Kim",      "Grace",   {^1995-08-08}, "F", "SUNL"
    ENDIF

    * ---- a few appointments + completed visits (auto-post charges) --------
    LOCAL lcId
    lcId = BookAppt("P0000001", "1000000001", DATE()+1, "09:00", 20, "OFFICE")
    lcId = BookAppt("P0000002", "1000000002", DATE()+1, "10:30", 30, "CONSUL")
    lcId = BookAppt("P0000003", "1000000003", DATE()+2, "14:00", 15, "XRAY")

    * complete a past visit so there is A/R to show.
    * P0000006 = senior on a provincial plan -> patient responsibility $0.
    lcId = BookAppt("P0000006", "1000000001", DATE()-40, "11:00", 20, "OFFICE")
    DO SetStatus WITH lcId, "C"
    DO SetStatus WITH lcId, "I"
    DO SetStatus WITH lcId, "D"      && posts the charge, ages 40 days

    * P0000003 = private insurer (80%) + taxable service -> real balance ~$21.
    lcId = BookAppt("P0000003", "1000000004", DATE()-70, "13:00", 45, "PHYSIO")
    DO SetStatus WITH lcId, "C"
    DO SetStatus WITH lcId, "I"
    DO SetStatus WITH lcId, "D"      && posts the charge, ages 70 days ("60" bucket)

    WAIT WINDOW "Synthetic demo data loaded." TIMEOUT 1
    RETURN

    PROCEDURE AddPatient
        LPARAMETERS tcLast, tcFirst, tdDob, tcSex, tcPay
        DO SavePatient WITH "", tcLast, tcFirst, tdDob, tcSex, ;
            "416-555-0100", "1 Main St", "Toronto", "ON", "M5V 2T6", tcPay
    ENDPROC
ENDPROC
