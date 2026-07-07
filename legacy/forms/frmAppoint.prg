*==============================================================================
* Form.......: frmAppoint.prg   (represents frmAppoint.scx)
* Purpose....: Appointment scheduling. Delegates to APPOINT.PRG for booking,
*              the status workflow and slot checks.
*==============================================================================
DEFINE CLASS frmAppoint AS Form
    Caption    = "Appointment Scheduling"
    Width      = 660
    Height     = 480
    AutoCenter = .T.

    ADD OBJECT grdAppt AS Grid WITH Left=10, Top=10, Width=640, Height=200, RecordSource="appoint"

    ADD OBJECT lblMrn  AS Label   WITH Left=10,  Top=225, Caption="Patient MRN:"
    ADD OBJECT txtMrn  AS TextBox WITH Left=110, Top=223, Width=90
    ADD OBJECT lblNpi  AS Label   WITH Left=10,  Top=255, Caption="Provider NPI:"
    ADD OBJECT txtNpi  AS TextBox WITH Left=110, Top=253, Width=110
    ADD OBJECT lblDate AS Label   WITH Left=10,  Top=285, Caption="Date (YMD):"
    ADD OBJECT txtDate AS TextBox WITH Left=110, Top=283, Width=90
    ADD OBJECT lblTime AS Label   WITH Left=230, Top=285, Caption="Time HH:MM:"
    ADD OBJECT txtTime AS TextBox WITH Left=320, Top=283, Width=60
    ADD OBJECT lblDur  AS Label   WITH Left=410, Top=285, Caption="Min:"
    ADD OBJECT txtDur  AS TextBox WITH Left=450, Top=283, Width=50, Value=20
    ADD OBJECT lblSvc  AS Label   WITH Left=10,  Top=315, Caption="Service:"
    ADD OBJECT txtSvc  AS TextBox WITH Left=110, Top=313, Width=90

    ADD OBJECT cmdBook    AS CommandButton WITH Left=10,  Top=430, Width=90, Caption="\<Book"
    ADD OBJECT cmdConfirm AS CommandButton WITH Left=110, Top=430, Width=90, Caption="Con\<firm"
    ADD OBJECT cmdStart   AS CommandButton WITH Left=210, Top=430, Width=90, Caption="\<Start"
    ADD OBJECT cmdDone    AS CommandButton WITH Left=310, Top=430, Width=90, Caption="\<Complete"
    ADD OBJECT cmdCancel  AS CommandButton WITH Left=410, Top=430, Width=90, Caption="Cance\<l"
    ADD OBJECT cmdClose   AS CommandButton WITH Left=560, Top=430, Width=90, Caption="Clos\<e", Cancel=.T.

    PROCEDURE cmdBook.Click
        LOCAL lcId
        lcId = BookAppt(THISFORM.txtMrn.Value, THISFORM.txtNpi.Value, ;
            THISFORM.txtDate.Value, THISFORM.txtTime.Value, ;
            THISFORM.txtDur.Value, THISFORM.txtSvc.Value)
        IF EMPTY(lcId)
            WAIT WINDOW gcLastError TIMEOUT 2
        ELSE
            WAIT WINDOW "Booked " + lcId TIMEOUT 1
            THISFORM.grdAppt.Refresh()
        ENDIF
    ENDPROC

    PROCEDURE cmdConfirm.Click
        THISFORM.DoStatus("C")
    ENDPROC
    PROCEDURE cmdStart.Click
        THISFORM.DoStatus("I")
    ENDPROC
    PROCEDURE cmdDone.Click
        THISFORM.DoStatus("D")     && triggers auto-post of the charge (BR-19)
    ENDPROC

    PROCEDURE cmdCancel.Click
        LOCAL lnFee
        IF NOT EOF("appoint")
            lnFee = CancelFee(appoint.apptid, "CANCEL")
            IF SetStatus(appoint.apptid, "X")
                IF lnFee > 0
                    WAIT WINDOW "Late-cancel fee $" + TRANSFORM(lnFee) TIMEOUT 2
                ENDIF
                THISFORM.grdAppt.Refresh()
            ELSE
                WAIT WINDOW gcLastError TIMEOUT 2
            ENDIF
        ENDIF
    ENDPROC

    PROCEDURE DoStatus
        LPARAMETERS tcNew
        IF NOT EOF("appoint")
            IF SetStatus(appoint.apptid, tcNew)
                THISFORM.grdAppt.Refresh()
            ELSE
                WAIT WINDOW gcLastError TIMEOUT 2
            ENDIF
        ENDIF
    ENDPROC

    PROCEDURE cmdClose.Click
        THISFORM.Release()
    ENDPROC
ENDDEFINE
