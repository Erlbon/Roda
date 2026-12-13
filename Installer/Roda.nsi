;--------------------------------
; Roda.nsi - the Roda installer (Roda addition, 2 Dec 2026, cards 490 and 500; replaces Cairo's CairoShell*.nsi)
;
; Compile Roda_x64.nsi (it sets the defines below). By default the files come from the x64 publish profile's folder;
; another folder can be given: makensis /DSRCDIR=C:\path\to\publish Roda_x64.nsi
;
; Per user, no administrator rights: Roda goes to %LOCALAPPDATA%\Programs\Roda and only the current user's settings
; are written (HKCU). That also means the installer can start Roda again after an update as you, not as an
; administrator (an elevated installer cannot hand a program back to you when Explorer is not running).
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

Name "Roda"
Unicode True
OutFile "RodaSetup_${ARCNAME}.exe"
InstallDir "$LOCALAPPDATA\Programs\Roda"
InstallDirRegKey HKCU "Software\Roda" "Install_Dir"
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

Var Update
Var StartedSilent
Var RodaIsShell
Var RodaFolder
Var StartsText

; Roda's folder (2773): the same value Roda reads and writes, RodaFolder.ChoiceKey and ChoiceValue
!define MUI_PAGE_HEADER_TEXT "Roda's folder"
!define MUI_PAGE_HEADER_SUBTEXT "Where should Roda keep its things?"
!define MUI_DIRECTORYPAGE_TEXT_TOP "Machines, QEMU, Android apps and Spokes go in one folder. You can copy it by hand, and change it later in Settings.$\r$\n$\r$\n$StartsText"
!define MUI_DIRECTORYPAGE_TEXT_DESTINATION "Roda's folder"
!define MUI_DIRECTORYPAGE_VARIABLE $RodaFolder
; FolderPageLeave checks the folder, so a whole drive can become <drive>\Roda instead of greying out Install
!define MUI_DIRECTORYPAGE_VERIFYONLEAVE
!define MUI_PAGE_CUSTOMFUNCTION_PRE FolderPagePre
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE FolderPageLeave
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

;--------------------------------
; Install

Section "Roda"
  SetOutPath "$INSTDIR"

  Call CloseRodaIfRunning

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

  CreateDirectory "$SMPROGRAMS\Roda"
  CreateShortcut "$SMPROGRAMS\Roda\Roda.lnk" "$INSTDIR\Roda.exe"
  ; 3021A (13 Dec 2026): Roda's settings make Roda the shell; an older setup's shortcut for it goes
  Delete "$SMPROGRAMS\Roda\Make Roda my shell.lnk"
  CreateShortcut "$SMPROGRAMS\Roda\Go back to Explorer.lnk" "$INSTDIR\Roda.exe" "/explorershell=true"
  CreateShortcut "$SMPROGRAMS\Roda\Uninstall Roda.lnk" "$INSTDIR\Uninstall Roda.exe"

  WriteRegStr HKCU "Software\Roda" "Install_Dir" "$INSTDIR"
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

  ${If} $RodaFolder != ""
    WriteRegStr HKCU "Software\Roda" "Folder" "$RodaFolder"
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
  StrCpy $Update "0"
  ${If} ${FileExists} "$INSTDIR\Roda.exe"
    StrCpy $Update "1"
  ${EndIf}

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
  ${EndIf}
  ; no /SD: a silent update says so too
  MessageBox MB_OK|MB_ICONSTOP "Roda was not updated: a file in its folder is in use. Restart Windows, then install the update again."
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
    MessageBox MB_OK|MB_ICONEXCLAMATION "Roda may not make folders in $0."
    Abort
  ${EndIf}
  RMDir "$0\.roda-setup-check"
FunctionEnd

Function .onInstSuccess
  ; the installer runs as you (no administrator rights), so Roda starts as you as well
  Exec '"$INSTDIR\Roda.exe"'
FunctionEnd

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
    IfFileExists "$INSTDIR\Roda.exe" 0 forceClose
      nsExec::Exec /TIMEOUT=4000 '"$INSTDIR\Roda.exe" /quit'
      Pop $0
      Sleep 500
    forceClose:
    ; every remaining Roda.exe at once: the shell and its watchdog (card 482).
    nsExec::Exec '"$SYSDIR\taskkill.exe" /F /IM Roda.exe'
    Pop $0
    Sleep 1500
  done:
FunctionEnd

;--------------------------------
; Uninstall

Section "Uninstall"
  System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "Roda")p.R1'
  IntPtrCmp $R1 0 notRunning
    System::Call 'kernel32::CloseHandle(p $R1)'
    MessageBox MB_OKCANCEL|MB_ICONQUESTION "Roda is running and will be closed now." /SD IDOK IDOK closeIt
    Quit
  closeIt:
    IfFileExists "$INSTDIR\Roda.exe" 0 forceCloseUn
      nsExec::Exec /TIMEOUT=4000 '"$INSTDIR\Roda.exe" /quit'
      Pop $0
      Sleep 500
    forceCloseUn:
    nsExec::Exec '"$SYSDIR\taskkill.exe" /F /IM Roda.exe'
    Pop $0
    Sleep 1500
  notRunning:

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
  IfFileExists "$2\Roda\w11ppi-panel-off.txt" 0 panelDone
    ExecShellWait "runas" "$INSTDIR\Roda.exe" "/w11ppi-panel on"
  panelDone:

  ; 2825 (12 Dec 2026): the search helper's sign-in task and its copy in %ProgramFiles%\Roda\SearchHost go, with
  ; administrator rights (Windows asks). A task left behind would start, as administrator, whatever is later put where
  ; Roda was. Asked only when fast search was turned on.
  StrCpy $3 "0"
  IfFileExists "$PROGRAMFILES64\Roda\SearchHost\*.*" 0 +2
    StrCpy $3 "1"
  nsExec::Exec '"$SYSDIR\schtasks.exe" /query /tn "Roda search"'
  Pop $0
  ${If} $0 == "0"
    StrCpy $3 "1"
  ${EndIf}
  ; Prefer the administrator-protected copy in %ProgramFiles%\Roda\SearchHost so uninstall does not elevate a user-writable binary.
  ${If} $3 == "1"
    ${If} ${FileExists} "$PROGRAMFILES64\Roda\SearchHost\RodaSearchHost.exe"
      ExecShellWait "runas" "$PROGRAMFILES64\Roda\SearchHost\RodaSearchHost.exe" "--uninstall"
    ${ElseIf} ${FileExists} "$INSTDIR\RodaSearchHost.exe"
      ExecShellWait "runas" "$INSTDIR\RodaSearchHost.exe" "--uninstall"
    ${EndIf}
  ${EndIf}

  ; 11 Dec 2026: one's own mouse cursors come back, if Roda's are in use (their files go with Roda's folder)
  ExecWait '"$INSTDIR\Roda.exe" /cursors-back'

  ; 2674A (11 Dec 2026): one question about what Roda's Spoke Manager added outside Roda's folder
  Call un.PartsOutside

  ExecWait '"$INSTDIR\Roda.exe" /signin-start=off'   ; the sign-in task
  DeleteRegValue HKCU "${RUNKEY}" "Roda"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\Roda"
  RMDir /r "$SMPROGRAMS\Roda"
  ; Guard against tampered Install_Dir / /D= pointing outside a Roda folder
  ${If} ${FileExists} "$INSTDIR\Roda.exe"
    RMDir /r "$INSTDIR"
  ${EndIf}
SectionEnd

; 2674A (11 Dec 2026): the Spoke Manager keeps %LOCALAPPDATA%\Roda\parts-outside.txt (UTF-16LE, CRLF), listing what it
; added outside the setup's folder: "name=" starts an item, "folder=" is its program folder, "record=" a Spoke's
; registry record under HKCU\Software\Spokes. A Spoke installed by its own setup is never listed, and Roda's wallpapers
; live in the setup's folder and go with it. One question, only when something can be removed; No is the default (and the
; answer of a silent uninstall). Yes takes away the program folders and their records; settings and data stay. While a
; listed folder is still there, the lists stay too.
Function un.PartsOutside
  StrCpy $R5 "$LOCALAPPDATA\Roda\parts-outside.txt"
  IfFileExists "$R5" 0 partsDone
  ; Roda's folder, as Roda reads it (RodaFolder.Root)
  ReadRegStr $R7 HKCU "Software\Roda" "Folder"
  ${If} $R7 == ""
    StrCpy $R7 $WINDIR 3
    StrCpy $R7 "$R7Roda"
  ${EndIf}
  StrCpy $0 $R7 1 -1
  ${If} $0 == "\"
    StrCpy $R7 $R7 -1
  ${EndIf}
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
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Roda's Spoke Manager added these:$\r$\n$R6$\r$\n$\r$\nRemove them too? Their settings and data stay." /SD IDNO IDYES removeParts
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
        ; not RMDir /r: it goes through a junction and empties the folder the junction points at
        System::Call '*(&t${NSIS_MAX_STRLEN} R3) p.r1' ; zeroed, so the list of one ends in two nulls
        System::Call '*(p 0, i 3, p r1, p 0, &i2 0x614, i 0, p 0, p 0) p.r2' ; FO_DELETE; no windows, no questions
        System::Call 'shell32::SHFileOperationW(p r2) i'
        System::Free $1
        System::Free $2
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
    Delete "$LOCALAPPDATA\Roda\parts-installed.json"
  ${EndIf}
  DeleteRegKey /ifempty HKCU "Software\Spokes"
  partsDone:
FunctionEnd

; $R4 = "1" when Yes may remove the folder in $R3: it is there, and it is a place the Spoke Manager puts parts
; (SpokeList.ResolveFolder and OldSpokeFolder; $R7 is Roda's folder). Anything running as the user can write the list, so
; nothing else is ever removed.
Function un.MayRemovePart
  StrCpy $R4 "0"
  IfFileExists "$R3\*.*" 0 done
  Push $R3
  Push ".."
  Call un.StrContains
  Pop $0
  StrCmp $0 "1" done
  ; the drive: parts in spokes.json
  StrCmp $R3 "$R7\QEMU" yes
  StrCmp $R3 "$R7\WineDroid" yes
  StrCmp $R3 "$R7\scrcpy" yes
  ; or one Spoke's folder: in Roda's folder, or where it went before 2771B
  StrCpy $1 "$R7\Spokes\"
  StrLen $0 $1
  StrCpy $2 $R3 $0
  StrCmp $2 $1 oneName
  StrCpy $1 "$LOCALAPPDATA\Programs\Spoke-"
  StrLen $0 $1
  StrCpy $2 $R3 $0
  StrCmp $2 $1 0 done
  oneName:
  StrCpy $2 $R3 "" $0
  StrCmp $2 "" done
  ; Windows drops a final dot or space, so "Spokes\." is Spokes itself
  StrCpy $1 $2 1 -1
  StrCmp $1 "." done
  StrCmp $1 " " done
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
  yes:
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
