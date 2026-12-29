;--------------------------------
; Roda.nsi - the Roda installer (Roda addition, 2 Dec 2026, cards 490 and 500; replaces Cairo's CairoShell*.nsi)
;
; Compile Roda_x64.nsi (it sets the defines below). By default the files come from the x64 publish profile's folder;
; another folder can be given: makensis /DSRCDIR=C:\path\to\publish Roda_x64.nsi
;
; Per user, no administrator rights: only the current user's settings are written (HKCU). That also means the
; installer can start Roda again after an update as you, not as an administrator (an elevated installer cannot hand a
; program back to you when Explorer is not running).
;
; 2775A 2776A (13 Dec 2026): Roda goes in <Roda folder>\System, one copy for the PC. The Roda folder is the one in
; HKCU\Software\Roda "Folder" (2773), else C:\Roda on the system drive. A folder or System the setup makes gets Roda's
; permissions (Roda.Places' RodaFolderAccess). A System another account put there, which this account may not change, is
; used as it is. An update from %LOCALAPPDATA%\Programs\Roda removes the old copy; Roda moves its settings into Home
; itself at its next start.
;
; 3020A (13 Dec 2026): one page, Roda's folder, shown only on a first install and only while the folder is not set; then
; Install. A first install starts Roda at sign-in beside Windows, unless Roda is the logon shell already. Roda always
; starts when the setup ends. Making Roda the logon shell is in Roda's settings only.
;
; Updating (question 453A, 3020A): run a newer installer. It shows no pages. If Roda is running, it is closed (after a
; question; at once with /S), the files are replaced, and Roda is started again.

!ifndef ARCNAME | SRCDIR_DEFAULT
!error "Compile Roda_x64.nsi instead"
!endif
!ifndef SRCDIR
!define SRCDIR "${SRCDIR_DEFAULT}"
!endif

!getdllversion "${SRCDIR}\Roda.exe" RODA_V_
!define RODA_VERSION "${RODA_V_1}.${RODA_V_2}.${RODA_V_3}"

SetCompressor lzma

Name "Roda"
Unicode True
OutFile "RodaSetup_${ARCNAME}.exe"
; set in .onInit from the Roda folder: <Roda folder>\System
InstallDir "$LOCALAPPDATA\Programs\Roda"
RequestExecutionLevel user
; no Finish page (3020A): the window closes when the files are in, and Roda starts
AutoCloseWindow true
SpaceTexts none

!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Roda"
!define WINLOGON "Software\Microsoft\Windows NT\CurrentVersion\Winlogon"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"

!define MUI_ABORTWARNING
!define MUI_ICON "..\src\Roda\Application.ico"
!define MUI_UNICON "..\src\Roda\Application.ico"
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "InUse.nsh"
!include "FileFunc.nsh"
!include "nsDialogs.nsh"

Var Update
Var StartedSilent
Var UnAdminLeft  ; uninstaller: the steps that need administrator rights and were skipped
Var RodaIsShell
Var RodaFolder   ; the Roda folder; Roda itself goes in its System
Var StartsText
Var OldDir       ; where the setup put Roda last (Install_Dir)
Var Shared       ; 1 when System is another account's copy, used as it is
Var UnRoot       ; the uninstaller's Roda folder, one up from System
Var UnUser
Var UnOthers     ; 1859A: the other accounts the uninstaller could not put Explorer back for, "A, B"
Var UnRestart    ; 1859A: accounts whose registry Windows kept open: the PC must restart before they sign in
Var UnHome       ; 2778A: the page's boxes, then their states
Var UnMachines
Var UnAndroid
Var UnTools
Var UnSpokes
Var UnBoxes      ; how many boxes the page shows
Var UnY

; Roda's folder (2773): the same value Roda reads and writes, RodaFolder.ChoiceKey and ChoiceValue
!define MUI_PAGE_HEADER_TEXT "Roda's folder"
!define MUI_PAGE_HEADER_SUBTEXT "Where should Roda keep its things?"
!define MUI_DIRECTORYPAGE_TEXT_TOP "Roda keeps everything in one folder: Roda itself, your settings, machines, Android apps and Spokes. You can copy it by hand, and change it later in Settings.$\r$\n$\r$\n$StartsText"
!define MUI_DIRECTORYPAGE_TEXT_DESTINATION "Roda's folder"
!define MUI_DIRECTORYPAGE_VARIABLE $RodaFolder
; FolderPageLeave checks the folder, so a whole drive can become <drive>\Roda instead of greying out Install
!define MUI_DIRECTORYPAGE_VERIFYONLEAVE
!define MUI_PAGE_CUSTOMFUNCTION_PRE FolderPagePre
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE FolderPageLeave
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
UninstPage custom un.KeepPage un.KeepPageLeave
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

;--------------------------------
; Install

Section "Roda"
  StrCpy $INSTDIR "$RodaFolder\System"

  Call CloseRodaIfRunning

  ; the Roda folder and its System get Roda's permissions when the setup makes them (as RodaFolderAccess's shared and
  ; program folders: SYSTEM, Administrators; every account may look in and make its own folder, or read and run)
  ${IfNot} ${FileExists} "$RodaFolder\*.*"
    CreateDirectory "$RodaFolder"
    nsExec::Exec '"$SYSDIR\icacls.exe" "$RodaFolder" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-11:(RX,AD) *S-1-3-0:(OI)(CI)(IO)F'
    Pop $0
  ${EndIf}
  ${IfNot} ${FileExists} "$INSTDIR\*.*"
    CreateDirectory "$INSTDIR"
    ReadEnvStr $1 "USERNAME"
    ReadEnvStr $2 "USERDOMAIN"
    nsExec::Exec '"$SYSDIR\icacls.exe" "$INSTDIR" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX "$2\$1:(OI)(CI)M"'
    Pop $0
  ${EndIf}

  ; one copy for the PC: a System another account put there, which this account may not change, is used as it is
  StrCpy $Shared "0"
  ${If} ${FileExists} "$INSTDIR\Roda.exe"
    ClearErrors
    FileOpen $0 "$INSTDIR\setup-test.tmp" w
    ${If} ${Errors}
      StrCpy $Shared "1"
      DetailPrint "Roda is in $INSTDIR already, put there by another account; this account uses that copy"
    ${Else}
      FileClose $0
      Delete "$INSTDIR\setup-test.tmp"
    ${EndIf}
  ${EndIf}
  SetOutPath "$INSTDIR"

  ${If} $Shared == "0"
  ; 1866A-1868A (6 Dec 2026): the parts were CairoDesktop.*.dll and the default theme Themes\Cairo.xaml before the
  ; rename; an install over an older Roda removes them, so the theme list does not offer "Cairo" again.
  DetailPrint "Removing the old CairoDesktop.*.dll files and Themes\Cairo.xaml"
  Delete "$INSTDIR\CairoDesktop.*.dll"
  Delete "$INSTDIR\CairoDesktop.*.pdb"
  Delete "$INSTDIR\Themes\Cairo.xaml"
  ; 1873C 1883B (6 Dec 2026): Cairo's five old themes are gone and Ianitor / Ianitor Light are now Dark / Light
  DetailPrint "Removing the old theme files (Fade, Flat, Flat Accent, White, MiniMeow, Ianitor, Ianitor Light)"
  Delete "$INSTDIR\Themes\Fade.xaml"
  Delete "$INSTDIR\Themes\Flat.xaml"
  Delete "$INSTDIR\Themes\Flat Accent.xaml"
  Delete "$INSTDIR\Themes\White.xaml"
  Delete "$INSTDIR\Themes\MiniMeow.xaml"
  Delete "$INSTDIR\Themes\Ianitor.xaml"
  Delete "$INSTDIR\Themes\Ianitor Light.xaml"
  ; 26 Dec 2026: the packages' API documentation (14 MB) is no longer in the setup
  DetailPrint "Removing the old API documentation (.xml)"
  Delete "$INSTDIR\Microsoft.Web.WebView2.*.xml"
  Delete "$INSTDIR\Microsoft.Windows.SDK.NET.xml"

  DetailPrint "Installing Roda"
  ; the search helper (and Find files, while open) can still be running from here
  Call MoveInUseAside
  ; 2672C (10 Dec 2026): Roda's wallpapers are no longer in the setup. They are a part of their own on every Roda
  ; release (Roda-wallpapers.zip), fetched on Roda's Spokes page or its setup page. An update leaves the pictures an
  ; earlier setup put in $INSTDIR\Wallpapers where they are (File /r adds and replaces, it deletes nothing).
  File /r "${SRCDIR}\*.*"

  ; 2825 (12 Dec 2026): the search helper's sign-in task runs with administrator rights, so it must not name a program
  ; in this folder, which the user's own programs can write. A task made by an older Roda still does. The new helper,
  ; run here as you, runs that task once; started that way it has the task's rights, copies itself to
  ; %ProgramFiles%\Roda\SearchHost (administrators only), points the task there and carries on from the copy. No
  ; prompt. With fast search off, or the task already moved, it does nothing. At most a minute.
  IfFileExists "$INSTDIR\RodaSearchHost.exe" 0 helperDone
    DetailPrint "Checking the file search helper"
    nsExec::Exec /TIMEOUT=60000 '"$INSTDIR\RodaSearchHost.exe" --after-update'
    Pop $0
  helperDone:
  RMDir /r "$INSTDIR\in-use" ; what a helper that has now stopped no longer holds; else the next setup takes it
  ${EndIf}

  ; 2775A: an update from the old place (%LOCALAPPDATA%\Programs\Roda) removes the old copy; Roda moves its settings
  ; 3421: only a folder named Roda or System is taken away; a registry value pointing at any other folder holding a Roda.exe is left alone
  StrCpy $0 $OldDir 7 -7
  StrCpy $1 $OldDir 5 -5
  StrCpy $2 0
  ${If} $0 == "\System"
  ${OrIf} $1 == "\Roda"
    StrCpy $2 1
  ${EndIf}
  ; the new folder inside the old one (an install straight into Roda, now Roda\System) must not be taken away with it
  StrLen $3 $OldDir
  IntOp $3 $3 + 1
  StrCpy $3 $INSTDIR $3
  ${If} $OldDir != $INSTDIR
  ${AndIf} $2 == 1
  ${AndIf} $3 != "$OldDir\"
  ${AndIfNot} ${FileExists} "$OldDir\Home"       ; a Roda folder that holds the owner's things is not only a program folder
  ${AndIfNot} ${FileExists} "$OldDir\Machines"
  ${AndIfNot} ${FileExists} "$OldDir\Android"
  ${AndIf} ${FileExists} "$OldDir\Roda.exe"
    DetailPrint "Removing Roda's old copy in $OldDir"
    RMDir /r "$OldDir"
  ${EndIf}

  CreateDirectory "$SMPROGRAMS\Roda"
  CreateShortcut "$SMPROGRAMS\Roda\Roda.lnk" "$INSTDIR\Roda.exe"
  ; 3021A (13 Dec 2026): Roda's settings make Roda the shell; an older setup's shortcut for it goes
  Delete "$SMPROGRAMS\Roda\Make Roda my shell.lnk"
  CreateShortcut "$SMPROGRAMS\Roda\Go back to Explorer.lnk" "$INSTDIR\Roda.exe" "/explorershell=true"

  WriteRegStr HKCU "Software\Roda" "Folder" "$RodaFolder"
  WriteRegStr HKCU "Software\Roda" "Install_Dir" "$INSTDIR"
  ; 2776A 2777A: the logon shell and the sign-in start name this copy, never the old place
  ExecWait '"$INSTDIR\Roda.exe" /follow-roda'

  ${If} $Shared == "0"   ; else the uninstaller and its entry are the other account's
    CreateShortcut "$SMPROGRAMS\Roda\Uninstall Roda.lnk" "$INSTDIR\Uninstall Roda.exe"
    WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "Roda"
    WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" '"$INSTDIR\Roda.exe"'
    ; The version shown in Windows' list of installed apps, read from Roda.exe when the installer is compiled
    ; (was the placeholder "BUILD_VERSION", 7 Dec 2026)
    WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${RODA_VERSION}"
    WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "Roda"
    WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall Roda.exe"'
    WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
    WriteUninstaller "$INSTDIR\Uninstall Roda.exe"
  ${EndIf}

  ; 3020A: a first install starts Roda at sign-in beside Windows. A sign-in task (Windows delays programs in the Run key
  ; by up to a minute and more); Roda.exe falls back to the Run key itself where Windows refuses the task
  ${If} $Update == "0"
  ${AndIf} $RodaIsShell == "0"
    ExecWait '"$INSTDIR\Roda.exe" /signin-start=on' $0
    ${If} $0 != "0"
      WriteRegStr HKCU "${RUNKEY}" "Roda" '"$INSTDIR\Roda.exe"'
    ${EndIf}
  ${EndIf}
SectionEnd

Function .onInit
  ReadRegStr $OldDir HKCU "Software\Roda" "Install_Dir"
  ${If} $OldDir == ""
    StrCpy $OldDir "$LOCALAPPDATA\Programs\Roda"
  ${EndIf}
  StrCpy $Update "0"
  ${If} ${FileExists} "$OldDir\Roda.exe"
    StrCpy $Update "1"
  ${EndIf}
  ReadRegStr $RodaFolder HKCU "Software\Roda" "Folder"
  ${If} $RodaFolder == ""
    StrCpy $0 $WINDIR 3   ; the system drive, "C:\"
    StrCpy $RodaFolder "$0Roda"
  ${EndIf}
  StrCpy $INSTDIR "$RodaFolder\System"

  ReadRegStr $0 HKCU "${WINLOGON}" "Shell"
  Push $0
  Push "Roda.exe"
  Call StrContains
  Pop $RodaIsShell
  ${If} $RodaIsShell == "0"
    StrCpy $StartsText "Roda starts when you sign in, beside Windows' own desktop. To make it your whole desktop, use Roda settings."
  ${EndIf}

  ; 3020A: an update shows no pages. Silent from here on, so "Roda is running" asks only when the setup was not
  ; started with /S
  StrCpy $StartedSilent "0"
  ${If} ${Silent}
    StrCpy $StartedSilent "1"
  ${EndIf}
  ${If} $Update == "1"
    SetSilent silent
  ${EndIf}
FunctionEnd

Function .onInstFailed
  ; 3020A: the setup always leaves Roda running, so an update that failed starts the Roda that is still there
  ${If} ${FileExists} "$INSTDIR\Roda.exe"
    Exec '"$INSTDIR\Roda.exe"'
  ${ElseIf} ${FileExists} "$OldDir\Roda.exe"
    Exec '"$OldDir\Roda.exe"'
  ${EndIf}
  ; no /SD: a silent update says so too
  MessageBox MB_OK|MB_ICONSTOP "Roda was not updated. A file in its folder may be in use. Restart Windows, then install the update again."
FunctionEnd

; The page shows only while Roda's folder is not set (2773). A C:\Roda that already holds Roda's things is not asked
; about either: Roda keeps it as the folder without asking (RodaFolder.FirstPut).
Function FolderPagePre
  ReadRegStr $0 HKCU "Software\Roda" "Folder"
  ${If} $0 != ""
    Abort
  ${EndIf}
  StrCpy $1 "$WINDIR" 3
  ${DirState} "$1Roda" $2
  ${If} $2 == "1"
    Abort
  ${EndIf}
  StrCpy $RodaFolder "$1Roda"
FunctionEnd

; The checks Roda makes when a folder is picked (RodaFolderMove.Target and Check): a whole drive becomes <drive>\Roda;
; a folder on this PC's drives; Roda may make folders there
Function FolderPageLeave
  StrCpy $0 $RodaFolder 1 1
  StrLen $1 $RodaFolder
  ${If} $0 == ":"
  ${AndIf} $1 <= 3
    StrCpy $RodaFolder "$RodaFolder" 2
    StrCpy $RodaFolder "$RodaFolder\Roda"
  ${EndIf}
  StrCpy $0 $RodaFolder 1 -1
  ${If} $0 == "\"
    StrCpy $RodaFolder $RodaFolder -1
  ${EndIf}

  StrCpy $0 $RodaFolder 2 1
  ${If} $0 != ":\"
    MessageBox MB_OK|MB_ICONEXCLAMATION "$RodaFolder is not a folder on this PC's drives."
    Abort
  ${EndIf}

  StrCpy $0 $RodaFolder
  ${Do}
    ${IfThen} ${FileExists} "$0\*.*" ${|} ${ExitDo} ${|}
    ${GetParent} $0 $0
  ${LoopUntil} $0 == ""
  ${If} $0 == ""
    StrCpy $0 $RodaFolder
  ${EndIf}
  ClearErrors
  CreateDirectory "$0\.roda-setup-check"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONEXCLAMATION "Roda is not allowed to make folders in $0."
    Abort
  ${EndIf}
  RMDir "$0\.roda-setup-check"
FunctionEnd

Function .onInstSuccess
  ; the installer runs as you (no administrator rights), so Roda starts as you as well
  Exec '"$INSTDIR\Roda.exe"'
FunctionEnd

; 1982C: ends every Roda.exe that runs from the folder (after /quit only helpers and stragglers are left; other folders' Roda is not touched)
!macro EndMcpHelpers Dir
  ${If} "${Dir}" != ""
    ; the folder goes as a variable: a quote in its name would end the text in the command
    System::Call 'kernel32::SetEnvironmentVariable(t "RODA_HELPERS_IN", t "${Dir}")'
    ; Sysnative: this program is 32-bit, and a 32-bit PowerShell sees no path for the 64-bit Roda.exe
    nsExec::Exec "$\"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe$\" -NoProfile -NonInteractive -Command $\"Get-Process Roda -ErrorAction SilentlyContinue | Where-Object { $$_.Path -eq ($$env:RODA_HELPERS_IN + '\Roda.exe') } | Stop-Process -Force -PassThru | Wait-Process -Timeout 5$\""
    Pop $0
  ${EndIf}
!macroend

Function CloseRodaIfRunning
  System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "Roda")p.R1'
  IntPtrCmp $R1 0 done
    System::Call 'kernel32::CloseHandle(p $R1)'
    ${If} $StartedSilent == "0"
      MessageBox MB_OKCANCEL|MB_ICONQUESTION "Roda is running. It will be closed for the update and started again afterwards. While it is closed, the taskbar and desktop disappear for a few seconds." IDOK close
      Quit
    ${EndIf}
  close:
    DetailPrint "Closing Roda"
    ; Ask Roda to quit cleanly first so Explorer's taskbar and settings are restored, then force-close any stragglers.
    ; The running copy may be in the old place.
    StrCpy $1 "$INSTDIR"
    ${If} ${FileExists} "$OldDir\Roda.exe"
      StrCpy $1 "$OldDir"
    ${EndIf}
    IfFileExists "$1\Roda.exe" 0 forceClose
      nsExec::Exec /TIMEOUT=4000 '"$1\Roda.exe" /quit'
      Pop $0
      ; Wait up to 5 seconds for Roda to restore Explorer/save settings and release its mutex before forcing a kill.
      StrCpy $R2 0
      ${DoWhile} $R2 < 20
        System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "Roda")p.R1'
        IntPtrCmp $R1 0 done
        System::Call 'kernel32::CloseHandle(p $R1)'
        Sleep 250
        IntOp $R2 $R2 + 1
      ${Loop}
    forceClose:
    ; every remaining Roda.exe at once: the shell and its watchdog (card 482).
    nsExec::Exec '"$SYSDIR\taskkill.exe" /F /IM Roda.exe'
    Pop $0
    Sleep 1500
  done:
  ; 1982C: a helper of the AI programs (Roda.exe --mcp) can stay open for days with no Roda running: it would lock the files
  !insertmacro EndMcpHelpers "$INSTDIR"
  !insertmacro EndMcpHelpers "$OldDir"
FunctionEnd

;--------------------------------
; Uninstall

Section "Uninstall"
  ; 1859A (26 Dec 2026): another account on this PC may have chosen this Roda as its shell too. Its Shell value is in its own
  ; registry, which only administrators can open, so Roda.exe /shells-back puts Explorer back for it in one administrator
  ; step (Windows asks) and changes a value only when it names this Roda. This is first, before Roda is closed or anything
  ; is changed, so that No leaves everything as it was. Roda's files are not removed without a warning when it did not work:
  ; that account's next sign-in would look for a Roda that is gone. Only "0" (no other profile) goes on without a question.
  ; A silent uninstall asks nothing: it does the step only when it has administrator rights already, and otherwise
  ; removes nothing and sets exit code 4 (a caller sees it only when the uninstaller runs with _?=, as NSIS copies it to
  ; the temp folder otherwise).
  ; Whether Roda may be closed is asked before that: Cancel then leaves the other accounts as they were too.
  System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "Roda")p.R1'
  IntPtrCmp $R1 0 mayClose
    System::Call 'kernel32::CloseHandle(p $R1)'
    MessageBox MB_OKCANCEL|MB_ICONQUESTION "Roda is running and will be closed." /SD IDOK IDOK mayClose
    Quit
  mayClose:
  InitPluginsDir
  StrCpy $UnOthers ""
  StrCpy $UnRestart ""
  StrCpy $0 "9"
  ExecWait '"$INSTDIR\Roda.exe" /shells-back "$INSTDIR\Roda.exe" "$PLUGINSDIR\shells-back.txt" list' $0
  ${If} $0 != "0"
    ${If} $0 == "1"
      StrCpy $1 "quiet"
      ${IfNot} ${Silent}
        StrCpy $1 "ask"
        MessageBox MB_YESNO|MB_ICONQUESTION "Other accounts on this PC may have chosen Roda as their shell. Roda can put Explorer back for them. Windows will ask for administrator rights.$\r$\n$\r$\nPut Explorer back for them now?" IDYES +2
        StrCpy $1 ""
      ${EndIf}
      ${If} $1 == ""
        StrCpy $0 "2"
      ${Else}
        ExecWait '"$INSTDIR\Roda.exe" /shells-back "$INSTDIR\Roda.exe" "$PLUGINSDIR\shells-back.txt" $1' $0
      ${EndIf}
    ${Else}
      StrCpy $0 "9"
    ${EndIf}
    ${If} $0 != "0"
      Call un.ReadShellsFile
      ${If} $UnRestart != ""
        MessageBox MB_OK|MB_ICONEXCLAMATION "Windows kept the registry of these accounts open after Roda looked at it: $UnRestart$\r$\n$\r$\nRestart this PC before they sign in." /SD IDOK
      ${EndIf}
      ${If} $0 != "3"
        ${If} $0 == "1"
          StrCpy $2 "Roda could not put Explorer back for these accounts: $UnOthers"
        ${ElseIf} $0 == "2"
          StrCpy $2 "Roda did not look at the other accounts on this PC, because the step that needs administrator rights did not run (the rights were not given, or it could not start): $UnOthers"
        ${Else}
          StrCpy $2 "Roda could not look at the other accounts on this PC."
        ${EndIf}
        MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "$2$\r$\n$\r$\nIf one of them has Roda as its shell, its next sign-in looks for Roda and does not find it. Windows should then start Explorer instead. If the screen stays black, press Ctrl+Alt+Del, open Task Manager and run explorer.exe.$\r$\n$\r$\nRemove Roda anyway? No keeps Roda's files. Each of them can then sign in and choose Explorer in Roda's settings, or you can run this uninstaller again as administrator." /SD IDNO IDYES othersAccepted
        SetErrorLevel 4
        MessageBox MB_OK|MB_ICONINFORMATION "Roda was not removed. Roda and your own settings are as they were. Accounts that already got Explorer back keep it." /SD IDOK
        Quit
      ${EndIf}
    ${EndIf}
  ${EndIf}
  othersAccepted:

  System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "Roda")p.R1'
  IntPtrCmp $R1 0 notRunning
    System::Call 'kernel32::CloseHandle(p $R1)'
    IfFileExists "$INSTDIR\Roda.exe" 0 forceCloseUn
      nsExec::Exec /TIMEOUT=4000 '"$INSTDIR\Roda.exe" /quit'
      Pop $0
      StrCpy $R2 0
      ${DoWhile} $R2 < 20
        System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "Roda")p.R1'
        IntPtrCmp $R1 0 notRunning
        System::Call 'kernel32::CloseHandle(p $R1)'
        Sleep 250
        IntOp $R2 $R2 + 1
      ${Loop}
    forceCloseUn:
    nsExec::Exec '"$SYSDIR\taskkill.exe" /F /IM Roda.exe'
    Pop $0
    Sleep 1500
  notRunning:
  ; 1982C: also when no Roda runs, a helper of the AI programs (Roda.exe --mcp) can hold the files
  !insertmacro EndMcpHelpers "$INSTDIR"

  ; Explorer becomes the shell again, but only if the user's Shell value points at Roda
  ReadRegStr $0 HKCU "${WINLOGON}" "Shell"
  ${If} $0 != ""
    Push $0
    Push "Roda.exe"
    Call un.StrContains
    Pop $1
    ${If} $1 == "1"
      DeleteRegValue HKCU "${WINLOGON}" "Shell"
    ${EndIf}
  ${EndIf}

  ; 2025D (6 Dec 2026): W11PPI's info panel comes back. The per-user file that asked it to step aside goes; if Roda
  ; switched its task off for the whole PC (2025A), Roda.exe switches it on again, with administrator rights (Windows asks)
  Delete "$LOCALAPPDATA\Roda\info-stamp.json"
  ; (NSIS has no $COMMONAPPDATA; the old line never found the file. Fixed 7 Dec 2026)
  ReadEnvStr $2 "PROGRAMDATA"
  ; 3809A: only Roda's protected copy in %ProgramFiles%\Roda\Roda is run with administrator rights. Without it the step is
  ; skipped and the user is told at the end (the Roda folder, with its Roda.exe, is removed below).
  StrCpy $UnAdminLeft ""
  IfFileExists "$2\Roda\w11ppi-panel-off.txt" 0 panelDone
    ${If} ${FileExists} "$PROGRAMFILES64\Roda\Roda\Roda.exe"
      ExecShellWait "runas" "$PROGRAMFILES64\Roda\Roda\Roda.exe" "/w11ppi-panel on"
    ${Else}
      StrCpy $UnAdminLeft "$UnAdminLeft$\r$\n- W11PPI's info panel stays switched off. In a Command Prompt run as administrator: schtasks /Change /TN W11PPI-InfoOverlay /ENABLE"
    ${EndIf}
  panelDone:

  Call un.ProtectedCopies

  ; 11 Dec 2026: one's own mouse cursors come back, if Roda's are in use (their files go with Roda's folder)
  ExecWait '"$INSTDIR\Roda.exe" /cursors-back'
  ; 4279A (27 Dec 2026): Windows' own touchpad swipes, if a Roda ended while it held some
  ExecWait '"$INSTDIR\Roda.exe" /swipes-back'

  ; 2674A (11 Dec 2026): one question about what Roda's Spoke Manager added outside Roda's folder
  Call un.PartsOutside

  ExecWait '"$INSTDIR\Roda.exe" /signin-start=off'   ; the sign-in task
  DeleteRegValue HKCU "${RUNKEY}" "Roda"
  DeleteRegKey HKCU "Software\Classes\AppUserModelId\Erlbon.Roda"   ; 1860C: Roda's name in Windows' notification centre
  DeleteRegKey HKCU "${UNINSTKEY}"
  RMDir /r "$SMPROGRAMS\Roda"
  ; Guard against /D= pointing outside a Roda folder
  ${If} ${FileExists} "$INSTDIR\Roda.exe"
    RMDir /r "$INSTDIR"
  ${EndIf}

  ; 2778A: what was ticked on the page goes; the rest of the Roda folder stays
  ${If} $UnHome == ${BST_CHECKED}
    Push "$UnRoot\Home\$UnUser"
    Call un.RemoveFolder
  ${EndIf}
  ${If} $UnMachines == ${BST_CHECKED}
    Push "$UnRoot\Machines"   ; another account's machines stay (they are not this account's to delete)
    Call un.RemoveFolder
  ${EndIf}
  ${If} $UnAndroid == ${BST_CHECKED}
    Push "$UnRoot\Android"
    Call un.RemoveFolder
  ${EndIf}
  ${If} $UnTools == ${BST_CHECKED}
    Push "$UnRoot\QEMU"
    Call un.RemoveFolder
    Push "$UnRoot\Drivers"
    Call un.RemoveFolder
    Push "$UnRoot\AesopFenestra"
    Call un.RemoveFolder
    Push "$UnRoot\scrcpy"
    Call un.RemoveFolder
  ${EndIf}
  ${If} $UnSpokes == ${BST_CHECKED}
    Push "$UnRoot\Spokes"
    Call un.RemoveFolder
    Call un.DropSpokeRecords
  ${EndIf}
  ; the folder and its note stay unless nothing is left in it
  RMDir "$UnRoot\Home"
  RMDir "$UnRoot"
  ${If} ${FileExists} "$UnRoot\*.*"
    DeleteRegValue HKCU "Software\Roda" "Install_Dir"
  ${Else}
    DeleteRegKey HKCU "Software\Roda"
  ${EndIf}
  ${If} $UnAdminLeft != ""
    MessageBox MB_OK|MB_ICONEXCLAMATION "Roda was removed, but these steps need administrator rights and were not done:$UnAdminLeft" /SD IDOK
  ${EndIf}
SectionEnd

; Roda's protected copies in %ProgramFiles%\Roda (ProtectedFolder.cs) and the two Windows tasks that start a helper there go,
; with administrator rights: Windows asks once, and only when one of them is there. A task left behind would start, as
; administrator, whatever is later put there. Windows' own commands do it: a helper cannot delete the files it runs from.
; Roda\StartupTurnedOff stays: it holds the startup files that were turned off for every account.
Function un.ProtectedCopies
  Call un.ProtectedLeft
  ${If} $3 == "1"
    ExecShellWait "runas" "$SYSDIR\cmd.exe" '/d /c "(for %t in ("Roda search" "Spoke-Sincere sensors") do $SYSDIR\schtasks.exe /End /TN %t & $SYSDIR\schtasks.exe /Delete /TN %t /F) & $SYSDIR\ping.exe -n 3 127.0.0.1 & (for %f in (SearchHost Sincere PEroxide Roda) do rmdir /s /q "$PROGRAMFILES64\Roda\%f") & del /q "$PROGRAMFILES64\Roda\install-error.txt" & rmdir "$PROGRAMFILES64\Roda""' SW_HIDE
    Call un.ProtectedLeft
    ${If} $3 == "1"
      StrCpy $UnAdminLeft "$UnAdminLeft$\r$\n- Roda's helpers stay. In a Command Prompt run as administrator: schtasks /Delete /TN $\"Roda search$\" /F and schtasks /Delete /TN $\"Spoke-Sincere sensors$\" /F. Then delete SearchHost, Sincere, PEroxide and Roda in $PROGRAMFILES64\Roda."
    ${EndIf}
  ${EndIf}
FunctionEnd

; $3 = "1" when a protected copy or its task is there
Function un.ProtectedLeft
  nsExec::Exec '"$SYSDIR\schtasks.exe" /query /tn "Roda search"'
  Pop $0
  nsExec::Exec '"$SYSDIR\schtasks.exe" /query /tn "Spoke-Sincere sensors"'
  Pop $1
  StrCpy $3 "0"
  ${If} $0 == "0"
  ${OrIf} $1 == "0"
  ${OrIf} ${FileExists} "$PROGRAMFILES64\Roda\SearchHost\*.*"
  ${OrIf} ${FileExists} "$PROGRAMFILES64\Roda\Sincere\*.*"
  ${OrIf} ${FileExists} "$PROGRAMFILES64\Roda\PEroxide\*.*"
  ${OrIf} ${FileExists} "$PROGRAMFILES64\Roda\Roda\*.*"
    StrCpy $3 "1"
  ${EndIf}
FunctionEnd

; Deletes a folder and what is in it, as RMDir /r does, except that a junction or link goes alone: RMDir /r goes through
; it and empties the folder it points at. Not SHFileOperation: with one file in use it deletes nothing.
; Call with: Push folder, Call un.RemoveFolder
Function un.RemoveFolder
  Exch $R0
  Push $R1
  Push $R2
  Push $R3
  ; \\?\ lifts Windows' limit of 260 characters; in this form it is for a drive path only
  StrCpy $R1 $R0 1 1
  ${If} $R1 == ":"
    StrCpy $R0 "\\?\$R0"
  ${EndIf}
  System::Call 'kernel32::GetFileAttributesW(w R0) i.R1'
  ${If} $R1 != -1
    IntOp $R2 $R1 & 0x10    ; a folder
    IntOp $R3 $R1 & 0x400   ; a junction or link
    ${If} $R2 == 0
      Delete "$R0"
    ${Else}
      ${If} $R3 == 0
        FindFirst $R1 $R2 "$R0\*.*"
        ${DoWhile} $R2 != ""
          ${If} $R2 != "."
          ${AndIf} $R2 != ".."
            Push "$R0\$R2"
            Call un.RemoveFolder
          ${EndIf}
          FindNext $R1 $R2
        ${Loop}
        FindClose $R1
      ${EndIf}
      RMDir "$R0"
    ${EndIf}
  ${EndIf}
  Pop $R3
  Pop $R2
  Pop $R1
  Pop $R0
FunctionEnd

; After Roda's Spokes folder went: the records (HKCU\Software\Spokes, 2673A) of the Spokes that were in it. A Spoke
; installed elsewhere by its own setup keeps its record, and so does one whose folder could not be removed.
Function un.DropSpokeRecords
  StrLen $1 "$UnRoot\Spokes\"
  StrCpy $0 0
  ${Do}
    EnumRegKey $2 HKCU "Software\Spokes" $0
    ${IfThen} $2 == "" ${|} ${ExitDo} ${|}
    ReadRegStr $3 HKCU "Software\Spokes\$2" "Folder"
    StrCpy $4 $3 $1
    ${If} $4 == "$UnRoot\Spokes\"
    ${AndIfNot} ${FileExists} "$3\*.*"
      DeleteRegKey HKCU "Software\Spokes\$2"
    ${Else}
      IntOp $0 $0 + 1
    ${EndIf}
  ${Loop}
  DeleteRegKey /ifempty HKCU "Software\Spokes"
FunctionEnd

; 2778A (13 Dec 2026): Roda itself goes; one page lists the rest of the Roda folder with sizes, nothing ticked. A silent
; uninstall takes Roda itself only.
Function un.onInit
  ${GetParent} "$INSTDIR" $UnRoot
  ReadEnvStr $UnUser "USERNAME"
FunctionEnd

; 1859A: the account names that Roda.exe /shells-back wrote (UTF-16LE, a line each, F or R in front) into $UnOthers (F) and
; $UnRestart (R) as "A, B"
Function un.ReadShellsFile
  Push $R0
  Push $R1
  Push $R2
  StrCpy $UnOthers ""
  StrCpy $UnRestart ""
  ClearErrors
  FileOpen $R0 "$PLUGINSDIR\shells-back.txt" r
  ${IfNot} ${Errors}
    ${Do}
      FileReadUTF16LE $R0 $R1
      ${If} ${Errors}
        ${Break}
      ${EndIf}
      Push $R1
      Call un.TrimNewLine
      Pop $R1
      StrCpy $R2 $R1 1
      StrCpy $R1 $R1 "" 1
      ${If} $R1 != ""
        ${If} $R2 == "R"
          ${If} $UnRestart == ""
            StrCpy $UnRestart $R1
          ${Else}
            StrCpy $UnRestart "$UnRestart, $R1"
          ${EndIf}
        ${Else}
          ${If} $UnOthers == ""
            StrCpy $UnOthers $R1
          ${Else}
            StrCpy $UnOthers "$UnOthers, $R1"
          ${EndIf}
        ${EndIf}
      ${EndIf}
      ; a message holds 1023 characters at most: a long list is cut
      StrLen $R2 $UnOthers
      ${If} $R2 > 300
        StrCpy $UnOthers $UnOthers 300
      ${EndIf}
      StrLen $R2 $UnRestart
      ${If} $R2 > 300
        StrCpy $UnRestart $UnRestart 300
      ${EndIf}
    ${Loop}
    FileClose $R0
  ${EndIf}
  Pop $R2
  Pop $R1
  Pop $R0
FunctionEnd

; Pushes the size of a folder in MB (0 when it is missing). Call with: Push folder, Call un.SizeMB, Pop size
Function un.SizeMB
  Exch $R0
  Push $R1
  Push $R2
  StrCpy $R1 0
  ${If} ${FileExists} "$R0\*.*"
    ${GetSize} "$R0" "/S=0K /G=1" $R1 $R2 $R2
    IntOp $R1 $R1 + 1023   ; rounded up, so a small folder is not "0 MB"
    IntOp $R1 $R1 / 1024
  ${EndIf}
  StrCpy $R0 $R1
  Pop $R2
  Pop $R1
  Exch $R0
FunctionEnd

; Adds a folder's size in MB to $R3. Call with: Push folder, Call un.AddSize
Function un.AddSize
  Call un.SizeMB
  Pop $R2
  IntOp $R3 $R3 + $R2
FunctionEnd

; one box with the size in $R3, when $R3 is not empty: Box <var> "<text>"
!macro KeepBox VAR TEXT
  ${If} $R3 != ""
    StrCpy $R4 $UnY
    ${NSD_CreateCheckbox} 0 $R4u 100% 12u "${TEXT}, $R3 MB"
    Pop ${VAR}
    IntOp $UnY $UnY + 16
    IntOp $UnBoxes $UnBoxes + 1
  ${EndIf}
!macroend

; the size of one folder in $R3, or "" when it is missing
!macro FolderSize FOLDER
  StrCpy $R3 ""
  ${If} ${FileExists} "${FOLDER}\*.*"
    StrCpy $R3 0
    Push "${FOLDER}"
    Call un.AddSize
  ${EndIf}
!macroend

Function un.KeepPage
  ${GetFileName} "$INSTDIR" $0
  ${If} $0 != "System"
    Abort   ; not a Roda folder's System: nothing else to ask about
  ${EndIf}
  !insertmacro MUI_HEADER_TEXT "Roda's folder" "Roda itself is removed. The rest of $UnRoot stays unless you tick it."
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateLabel} 0 0 100% 20u "Tick what should go too. What is not ticked stays in $UnRoot, and a new Roda finds it there."
  Pop $0
  StrCpy $UnY 26
  StrCpy $UnBoxes 0
  !insertmacro FolderSize "$UnRoot\Home\$UnUser"
  !insertmacro KeepBox $UnHome "Your settings, logs and lists"
  !insertmacro FolderSize "$UnRoot\Machines"
  !insertmacro KeepBox $UnMachines "Machines"
  !insertmacro FolderSize "$UnRoot\Android"
  !insertmacro KeepBox $UnAndroid "Android apps and their data"
  StrCpy $R3 ""
  ${If} ${FileExists} "$UnRoot\QEMU\*.*"
  ${OrIf} ${FileExists} "$UnRoot\Drivers\*.*"
  ${OrIf} ${FileExists} "$UnRoot\AesopFenestra\*.*"
  ${OrIf} ${FileExists} "$UnRoot\scrcpy\*.*"
    StrCpy $R3 0
    Push "$UnRoot\QEMU"
    Call un.AddSize
    Push "$UnRoot\Drivers"
    Call un.AddSize
    Push "$UnRoot\AesopFenestra"
    Call un.AddSize
    Push "$UnRoot\scrcpy"
    Call un.AddSize
  ${EndIf}
  !insertmacro KeepBox $UnTools "QEMU, drivers, Aesop Fenestra and scrcpy"
  !insertmacro FolderSize "$UnRoot\Spokes"
  !insertmacro KeepBox $UnSpokes "Spokes"
  ${If} $UnBoxes == 0
    Abort
  ${EndIf}
  nsDialogs::Show
FunctionEnd

Function un.KeepPageLeave
  ${If} $UnHome != ""
    ${NSD_GetState} $UnHome $UnHome
  ${EndIf}
  ${If} $UnMachines != ""
    ${NSD_GetState} $UnMachines $UnMachines
  ${EndIf}
  ${If} $UnAndroid != ""
    ${NSD_GetState} $UnAndroid $UnAndroid
  ${EndIf}
  ${If} $UnTools != ""
    ${NSD_GetState} $UnTools $UnTools
  ${EndIf}
  ${If} $UnSpokes != ""
    ${NSD_GetState} $UnSpokes $UnSpokes
  ${EndIf}
FunctionEnd

; 2674A (11 Dec 2026): the Spoke Manager keeps parts-outside.txt in Roda's small files (UTF-16LE, CRLF), listing what it
; added: "name=" starts an item, "folder=" is its program folder, "record=" a Spoke's registry record under
; HKCU\Software\Spokes. A Spoke installed by its own setup is never listed. What is in Roda's folder is the page's (2778A);
; this one question is for what is outside it, only when something there can be removed. No is the default (and the answer
; of a silent uninstall). Yes takes away the program folders and their records; settings and data stay. While a listed
; folder is still there, the lists stay too.
Function un.PartsOutside
  ; 2775A: in Home since step 5; in the old place while the new Roda has not started yet
  StrCpy $R5 "$UnRoot\Home\$UnUser\parts-outside.txt"
  IfFileExists "$R5" +2
    StrCpy $R5 "$LOCALAPPDATA\Roda\parts-outside.txt"
  IfFileExists "$R5" 0 partsDone
  StrCpy $R6 ""
  ClearErrors
  FileOpen $R0 "$R5" r
  IfErrors partsDone
  names:
    ClearErrors
    FileReadUTF16LE $R0 $R1
    IfErrors namesDone
    Push $R1
    Call un.TrimNewLine
    Pop $R1
    StrCpy $R2 $R1 5
    StrCmp $R2 "name=" 0 checkFolderLine
    StrCpy $R8 $R1 "" 5
    Goto names
  checkFolderLine:
    StrCpy $R2 $R1 7
    StrCmp $R2 "folder=" 0 names
    StrCpy $R3 $R1 "" 7
    Call un.MayRemovePart
    StrCmp $R4 "1" 0 names
    StrCpy $R6 "$R6$\r$\n    $R8 ($R3)"
    Goto names
  namesDone:
  FileClose $R0
  StrCmp $R6 "" partsDone
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Roda's Spoke Manager added these outside Roda's folder:$\r$\n$R6$\r$\n$\r$\nRemove them too? Their settings and data stay." /SD IDNO IDYES removeParts
  Goto partsDone
  removeParts:
  ClearErrors
  FileOpen $R0 "$R5" r
  IfErrors partsDone
  StrCpy $R8 "" ; "1" while the item's folder has been removed
  StrCpy $R9 "" ; "1" once a listed folder stays
  items:
    ClearErrors
    FileReadUTF16LE $R0 $R1
    IfErrors itemsDone
    Push $R1
    Call un.TrimNewLine
    Pop $R1
    StrCpy $R2 $R1 7
    StrCmp $R2 "folder=" 0 notFolder
      StrCpy $R3 $R1 "" 7
      StrCpy $R8 ""
      Call un.MayRemovePart
      ${If} $R4 == "1"
        DetailPrint "Removing $R3"
        Push "$R3"
        Call un.RemoveFolder
        ${IfNot} ${FileExists} "$R3\*.*"
          StrCpy $R8 "1"
        ${EndIf}
      ${EndIf}
      StrCmp $R8 "1" items
      StrCpy $R9 "1"
      Goto items
    notFolder:
    StrCmp $R2 "record=" 0 items
      StrCmp $R8 "1" 0 items
      StrCpy $R3 $R1 "" 7
      StrCmp $R3 "" items
      DeleteRegKey HKCU "Software\Spokes\$R3"
      Goto items
  itemsDone:
  FileClose $R0
  ${If} $R9 != "1"
    Delete "$R5"
    ; the manager's record of them goes with them
    ${GetParent} "$R5" $R7
    Delete "$R7\parts-installed.json"
  ${EndIf}
  DeleteRegKey /ifempty HKCU "Software\Spokes"
  partsDone:
FunctionEnd

; $R4 = "1" when Yes may remove the folder in $R3: it is there, and it is a Spoke's folder outside Roda's folder, where
; it went before 2771B (SpokeList.OldSpokeFolder). Anything running as the user can write the list, so nothing else is
; ever removed.
Function un.MayRemovePart
  StrCpy $R4 "0"
  IfFileExists "$R3\*.*" 0 done
  Push $R3
  Push ".."
  Call un.StrContains
  Pop $0
  StrCmp $0 "1" done
  StrCpy $1 "$LOCALAPPDATA\Programs\Spoke-"
  StrLen $0 $1
  StrCpy $2 $R3 $0
  StrCmp $2 $1 0 done
  ; directly in Programs, nothing deeper
  StrCpy $2 $R3 "" $0
  Push $2
  Push "\"
  Call un.StrContains
  Pop $1
  StrCmp $1 "1" done
  Push $2
  Push "/"
  Call un.StrContains
  Pop $1
  StrCmp $1 "1" done
  StrCpy $R4 "1"
  done:
FunctionEnd

; Takes the line break off the end of a line FileRead gave. Call with: Push line, Call un.TrimNewLine, Pop line
Function un.TrimNewLine
  Exch $R0
  Push $R1
  trimLoop:
    StrCpy $R1 $R0 1 -1
    StrCmp $R1 "$\r" trimOne
    StrCmp $R1 "$\n" trimOne
    Goto trimDone
  trimOne:
    StrCpy $R0 $R0 -1
    Goto trimLoop
  trimDone:
  Pop $R1
  Exch $R0
FunctionEnd

; Pushes "1" when the first string contains the second (case-insensitive), else "0". The setup and the uninstaller each
; need their own copy (NSIS), made from this one macro.
; Call with: Push haystack, Push needle, Call StrContains (un.StrContains), Pop result
!macro StrContainsFunction un
Function ${un}StrContains
  Exch $R1 ; needle
  Exch
  Exch $R0 ; haystack
  Push $R2
  Push $R3
  Push $R4
  StrLen $R3 $R1
  StrCpy $R4 0
  loop:
    StrCpy $R2 $R0 $R3 $R4
    StrCmp $R2 "" notfound
    StrCmp $R2 $R1 found
    IntOp $R4 $R4 + 1
    Goto loop
  found:
    StrCpy $R0 "1"
    Goto end
  notfound:
    StrCpy $R0 "0"
  end:
  Pop $R4
  Pop $R3
  Pop $R2
  Exch ; the two saved values lie the other way round: without this $$R0 and $$R1 come back swapped
  Pop $R1
  Exch $R0
FunctionEnd
!macroend
!insertmacro StrContainsFunction ""
!insertmacro StrContainsFunction "un."
