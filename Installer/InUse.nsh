; InUse.nsh - installing over programs that are running (used by Roda.nsi; Test-InUse.ps1 compiles it too)

!include "LogicLib.nsh"

; A silent setup otherwise leaves a file it cannot write as it is and says nothing: the search helper held the old .NET
; runtime through an update, and Roda was left half old, half new (13 Dec 2026). With skipping off the setup stops.
AllowSkipFiles off

; Windows will not write over a program or library in use, but it lets it be renamed. Each one in $INSTDIR that is held
; is moved into $INSTDIR\in-use and a free copy takes its place, so File replaces it and no file is ever missing. The
; program holding the old one runs on with it. The sub-folders are searched too (File /r writes into them): the stack
; holds the folders still to look through, with an empty string under them as the end.
Function MoveInUseAside
  RMDir /r "$INSTDIR\in-use"
  Push ""
  Push "$INSTDIR"
  ${Do}
    Pop $5
    ${If} $5 == ""
      ${Break}
    ${EndIf}
    FindFirst $0 $1 "$5\*.*"
    ${DoWhile} $1 != ""
      ${If} ${FileExists} "$5\$1\*.*"
        ${If} $1 != "."
        ${AndIf} $1 != ".."
          Push "$5\$1"
        ${EndIf}
      ${Else}
        StrCpy $2 $1 4 -4
        ${If} $2 == ".dll"
        ${OrIf} $2 == ".exe"
          ClearErrors
          FileOpen $3 "$5\$1" a
          ${If} ${Errors}
            CreateDirectory "$INSTDIR\in-use"
            GetTempFileName $4 "$INSTDIR\in-use"
            Delete $4
            ClearErrors
            Rename "$5\$1" $4
            ${If} ${Errors}
              FindClose $0
              Abort "$1 is in use and cannot be replaced"
            ${EndIf}
            CopyFiles /SILENT $4 "$5\$1"
          ${Else}
            FileClose $3
          ${EndIf}
        ${EndIf}
      ${EndIf}
      FindNext $0 $1
    ${Loop}
    FindClose $0
  ${Loop}
FunctionEnd
