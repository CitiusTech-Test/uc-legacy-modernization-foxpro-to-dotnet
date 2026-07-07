*==============================================================================
* Form.......: frmBilling.prg   (represents frmBilling.scx)
* Purpose....: Charge preview, posting, and payment entry. Delegates to
*              BILLING.PRG (CalcCharge / PostBill / ApplyPayment).
*==============================================================================
DEFINE CLASS frmBilling AS Form
    Caption    = "Billing & Payments"
    Width      = 620
    Height     = 420
    AutoCenter = .T.

    ADD OBJECT grdBill AS Grid WITH Left=10, Top=10, Width=600, Height=180, RecordSource="billing"

    ADD OBJECT lblMrn AS Label   WITH Left=10,  Top=205, Caption="Patient MRN:"
    ADD OBJECT txtMrn AS TextBox WITH Left=110, Top=203, Width=90
    ADD OBJECT lblSvc AS Label   WITH Left=10,  Top=235, Caption="Service:"
    ADD OBJECT txtSvc AS TextBox WITH Left=110, Top=233, Width=90
    ADD OBJECT lblPrev AS Label  WITH Left=10,  Top=265, Caption="Preview:", Width=580

    ADD OBJECT lblPay AS Label   WITH Left=10,  Top=300, Caption="Payment $:"
    ADD OBJECT txtPay AS TextBox WITH Left=110, Top=298, Width=90, Value=0

    ADD OBJECT cmdCalc AS CommandButton WITH Left=10,  Top=370, Width=100, Caption="\<Preview"
    ADD OBJECT cmdPost AS CommandButton WITH Left=120, Top=370, Width=100, Caption="Pos\<t Charge"
    ADD OBJECT cmdPay  AS CommandButton WITH Left=230, Top=370, Width=100, Caption="Apply Pa\<yment"
    ADD OBJECT cmdClose AS CommandButton WITH Left=510, Top=370, Width=100, Caption="Clos\<e", Cancel=.T.

    PROCEDURE cmdCalc.Click
        * BR-06..BR-10 breakdown shown in the UI before posting.
        LOCAL lcParts
        LOCAL ARRAY laP[6]
        lcParts = CalcCharge(THISFORM.txtMrn.Value, THISFORM.txtSvc.Value)
        ALINES(laP, lcParts, 1, "|")
        THISFORM.lblPrev.Caption = "Base " + laP[1] + " | Disc " + laP[2] + ;
            " | InsPaid " + laP[4] + " | Tax " + laP[5] + " | Patient " + laP[6]
    ENDPROC

    PROCEDURE cmdPost.Click
        IF PostBill(THISFORM.txtMrn.Value, "", THISFORM.txtSvc.Value)
            WAIT WINDOW "Charge posted." TIMEOUT 1
            THISFORM.grdBill.Refresh()
        ENDIF
    ENDPROC

    PROCEDURE cmdPay.Click
        LOCAL lnApplied
        lnApplied = ApplyPayment(THISFORM.txtMrn.Value, THISFORM.txtPay.Value)
        WAIT WINDOW "Applied $" + TRANSFORM(lnApplied) TIMEOUT 1
        THISFORM.grdBill.Refresh()
    ENDPROC

    PROCEDURE cmdClose.Click
        THISFORM.Release()
    ENDPROC
ENDDEFINE
