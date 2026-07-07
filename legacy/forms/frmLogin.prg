*==============================================================================
* Form.......: frmLogin.prg   (represents frmLogin.scx)
* Purpose....: Sign-on screen. Hard-coded credential table lookup -- classic
*              legacy pattern with the password check embedded in the UI event.
* Returns....: .T. to the caller (via READ TO) on successful login.
*==============================================================================
DEFINE CLASS frmLogin AS Form
    Caption   = "HealthFox - Sign On"
    Width     = 320
    Height    = 150
    AutoCenter = .T.
    BorderStyle = 2

    ADD OBJECT lblUser AS Label WITH Left=20, Top=20, Caption="User ID:"
    ADD OBJECT txtUser AS TextBox WITH Left=90, Top=18, Width=180
    ADD OBJECT lblPwd  AS Label WITH Left=20, Top=55, Caption="Password:"
    ADD OBJECT txtPwd  AS TextBox WITH Left=90, Top=53, Width=180, PasswordChar="*"
    ADD OBJECT cmdOk   AS CommandButton WITH Left=90, Top=95, Width=80, Caption="Sign On", Default=.T.
    ADD OBJECT cmdCancel AS CommandButton WITH Left=180, Top=95, Width=80, Caption="Cancel", Cancel=.T.

    PROCEDURE cmdOk.Click
        * UI/logic coupling: password rule lives right in the button handler.
        LOCAL lcU, lcP
        lcU = UPPER(ALLTRIM(THISFORM.txtUser.Value))
        lcP = ALLTRIM(THISFORM.txtPwd.Value)
        * BR-23 demo credential: ADMIN / clinic (do NOT do this in real life)
        IF lcU == "ADMIN" AND lcP == "clinic"
            gcUser = lcU
            gnLoggedIn = .T.
            THISFORM.Release()
        ELSE
            WAIT WINDOW "Invalid credentials." TIMEOUT 2
            THISFORM.txtPwd.Value = ""
            THISFORM.txtPwd.SetFocus()
        ENDIF
    ENDPROC

    PROCEDURE cmdCancel.Click
        gnLoggedIn = .F.
        THISFORM.Release()
    ENDPROC
ENDDEFINE
