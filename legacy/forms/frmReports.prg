*==============================================================================
* Form.......: frmReports.prg   (represents frmReports.scx)
* Purpose....: Report launcher. Builds the report cursors (REPORTS.PRG) then
*              runs the bound .FRX, or prints to a text file for the batch.
*==============================================================================
DEFINE CLASS frmReports AS Form
    Caption    = "Reports"
    Width      = 380
    Height     = 220
    AutoCenter = .T.

    ADD OBJECT lblDate AS Label   WITH Left=20, Top=20, Caption="As-of date (YMD):"
    ADD OBJECT txtDate AS TextBox WITH Left=150, Top=18, Width=90, ControlSource="", Value=DATE()

    ADD OBJECT cmdSched AS CommandButton WITH Left=20, Top=70,  Width=160, Caption="Daily \<Schedule"
    ADD OBJECT cmdAging AS CommandButton WITH Left=20, Top=110, Width=160, Caption="A/R \<Aging"
    ADD OBJECT cmdClose AS CommandButton WITH Left=20, Top=160, Width=160, Caption="Clos\<e", Cancel=.T.

    PROCEDURE cmdSched.Click
        DO RptDailySchedule WITH THISFORM.txtDate.Value, "schedule.txt"
        IF USED("csrSched")
            SELECT csrSched
            REPORT FORM reports\rptSchedule PREVIEW
        ENDIF
    ENDPROC

    PROCEDURE cmdAging.Click
        DO RptAging WITH THISFORM.txtDate.Value
        IF USED("csrAging")
            SELECT csrAging
            REPORT FORM reports\rptAging PREVIEW
        ENDIF
    ENDPROC

    PROCEDURE cmdClose.Click
        THISFORM.Release()
    ENDPROC
ENDDEFINE
