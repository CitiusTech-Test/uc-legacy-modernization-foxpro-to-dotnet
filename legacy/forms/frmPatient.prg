*==============================================================================
* Form.......: frmPatient.prg   (represents frmPatient.scx)
* Purpose....: Patient maintenance. Data-bound grid + detail textboxes wired
*              directly to the PATIENT work area (tight UI<->cursor coupling).
* Business logic is delegated to PATIENT.PRG (SavePatient / CalcAge).
*==============================================================================
DEFINE CLASS frmPatient AS Form
    Caption    = "Patient Maintenance"
    Width      = 640
    Height     = 460
    AutoCenter = .T.

    ADD OBJECT grdList AS Grid WITH Left=10, Top=10, Width=620, Height=180, ;
        RecordSource="patient", ReadOnly=.T.

    ADD OBJECT lblMrn   AS Label   WITH Left=10,  Top=205, Caption="MRN:"
    ADD OBJECT txtMrn   AS TextBox WITH Left=90,  Top=203, Width=90, ReadOnly=.T., ControlSource="patient.mrn"
    ADD OBJECT lblLast  AS Label   WITH Left=10,  Top=235, Caption="Last name:"
    ADD OBJECT txtLast  AS TextBox WITH Left=90,  Top=233, Width=180, ControlSource="patient.lastname"
    ADD OBJECT lblFirst AS Label   WITH Left=300, Top=235, Caption="First name:"
    ADD OBJECT txtFirst AS TextBox WITH Left=390, Top=233, Width=180, ControlSource="patient.firstname"
    ADD OBJECT lblDob   AS Label   WITH Left=10,  Top=265, Caption="DOB (YMD):"
    ADD OBJECT txtDob   AS TextBox WITH Left=90,  Top=263, Width=90, ControlSource="patient.dob"
    ADD OBJECT lblAge   AS Label   WITH Left=200, Top=265, Caption="Age:", Width=200
    ADD OBJECT lblBal   AS Label   WITH Left=300, Top=265, Caption="Balance:", Width=260

    ADD OBJECT cmdNew  AS CommandButton WITH Left=10,  Top=410, Width=90, Caption="\<New"
    ADD OBJECT cmdSave AS CommandButton WITH Left=110, Top=410, Width=90, Caption="\<Save"
    ADD OBJECT cmdDel  AS CommandButton WITH Left=210, Top=410, Width=90, Caption="\<Delete"
    ADD OBJECT cmdClose AS CommandButton WITH Left=540, Top=410, Width=90, Caption="\<Close", Cancel=.T.

    PROCEDURE grdList.AfterRowColChange
        LPARAMETERS nColIndex
        THISFORM.RefreshDerived()
    ENDPROC

    PROCEDURE RefreshDerived
        * BR-02 age + BR display of running balance -- computed in the UI here.
        IF NOT EOF("patient")
            THISFORM.lblAge.Caption = "Age: " + ALLTRIM(STR(CalcAge(patient.dob)))
            THISFORM.lblBal.Caption = "Balance: $" + ALLTRIM(TRANSFORM(patient.balance, "999,999.99"))
        ENDIF
    ENDPROC

    PROCEDURE cmdNew.Click
        * Blank the detail; SavePatient will assign the MRN on save.
        THISFORM.txtMrn.Value = ""
        THISFORM.txtLast.Value = ""
        THISFORM.txtFirst.Value = ""
    ENDPROC

    PROCEDURE cmdSave.Click
        LOCAL llOk
        llOk = SavePatient(THISFORM.txtMrn.Value, THISFORM.txtLast.Value, ;
            THISFORM.txtFirst.Value, THISFORM.txtDob.Value, "M", "", "", "", ;
            "ON", "M5V 2T6", "OHIP")
        IF llOk
            WAIT WINDOW "Saved." TIMEOUT 1
            THISFORM.grdList.Refresh()
        ENDIF
    ENDPROC

    PROCEDURE cmdDel.Click
        * BR-24 patients are never hard-deleted; flag inactive (soft delete).
        IF NOT EOF("patient")
            REPLACE patient.active WITH .F. IN patient
            THISFORM.grdList.Refresh()
        ENDIF
    ENDPROC

    PROCEDURE cmdClose.Click
        THISFORM.Release()
    ENDPROC
ENDDEFINE
