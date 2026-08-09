;--------------------------------
;Include Modern UI

  !include "MUI2.nsh"
  !include "x64.nsh"

;--------------------------------
;General

  ;Name and file
  Name "compLexity Demo Player 1.1.15"
  OutFile "coldemoplayer1115_install.exe"

  ;Default installation folder
  InstallDir "$PROGRAMFILES\compLexity Demo Player"

  ;Get installation folder from registry if available
  InstallDirRegKey HKCU "Software\compLexity Demo Player" ""

  ;Request application privileges for Windows Vista
  RequestExecutionLevel admin

  SetCompressor /SOLID lzma
  
  InstProgressFlags smooth colored
  
  Var runProgram

  ; Release output is self-contained apart from the .NET Framework 4.8 runtime.
  !define BUILD_OUTPUT "..\compLexity Demo Player\bin\Release"
  
;--------------------------------
;Interface Settings

  !define MUI_HEADERIMAGE
  !define MUI_HEADERIMAGE_BITMAP "win.bmp"
  !define MUI_ABORTWARNING

;--------------------------------
;Pages

  !insertmacro MUI_PAGE_WELCOME
  !insertmacro MUI_PAGE_DIRECTORY
  !insertmacro MUI_PAGE_INSTFILES
  !insertmacro MUI_PAGE_FINISH

  !insertmacro MUI_UNPAGE_WELCOME
  !insertmacro MUI_UNPAGE_CONFIRM
  !insertmacro MUI_UNPAGE_INSTFILES
  !insertmacro MUI_UNPAGE_FINISH

;--------------------------------
;Languages

  !insertmacro MUI_LANGUAGE "English"

;--------------------------------
; Icon

  Icon "..\compLexity Demo Player\data\col.ico"

;--------------------------------

Function .onInit

  ; .NET Framework 4.8 is Release 528040 or newer. Read the native
  ; registry view so a 32-bit NSIS build also works on 64-bit Windows.
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}

  ClearErrors
  ReadRegDWORD $R0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  SetRegView 32

  ${If} ${Errors}
  ${OrIf} $R0 < 528040
    MessageBox MB_OK|MB_ICONSTOP "Microsoft .NET Framework 4.8 or newer is required. Install it from Microsoft, then run this installer again."
    Abort
  ${EndIf}

FunctionEnd

;--------------------------------

Function .onInstSuccess

  ; associate with .dem files
  WriteRegStr HKCR ".dem" "" "compLexity Demo Player"
  WriteRegStr HKCR "compLexity Demo Player\DefaultIcon" "" "$INSTDIR\compLexity Demo Player.exe"
  WriteRegStr HKCR "compLexity Demo Player\Shell\open" "" "Open with compLexity Demo Player"
  WriteRegStr HKCR "compLexity Demo Player\Shell\open\command" "" '"$INSTDIR\compLexity Demo Player.exe" "%1"'
  
  ${If} $runProgram == 1
    Exec "$INSTDIR\compLexity Demo Player.exe"
  ${EndIf}
  
FunctionEnd

;--------------------------------
;Installer Sections

Section ""

  SectionIn RO
  StrCpy $runProgram 1

  ;*** BEGIN INSTALL FILES ***
  CreateDirectory "$LOCALAPPDATA\compLexity Demo Player"
  
  ; root
  SetOutPath "$INSTDIR"
  File "${BUILD_OUTPUT}\compLexity Demo Player.exe"
  File "${BUILD_OUTPUT}\compLexity Demo Player.exe.config"
  File "${BUILD_OUTPUT}\JsonExSerializer.dll"
  File "${BUILD_OUTPUT}\ICSharpCode.SharpZipLib.dll"
  File "${BUILD_OUTPUT}\ZedGraph.dll"
  File "${BUILD_OUTPUT}\readme.txt"
  File "${BUILD_OUTPUT}\copying.txt"
  
  ; config
  CreateDirectory "$INSTDIR\config"
  SetOutPath "$INSTDIR\config"
  File "${BUILD_OUTPUT}\config\steam.json"
  
  ; game configs
  CreateDirectory "$INSTDIR\config\goldsrc"
  SetOutPath "$INSTDIR\config\goldsrc"
  File /r "${BUILD_OUTPUT}\config\goldsrc\*.json"
  
  ; icons
  CreateDirectory "$INSTDIR\icons"
  SetOutPath "$INSTDIR\icons"
  File /r "${BUILD_OUTPUT}\icons\*.ico"

  ; maps
  ;CreateDirectory "$INSTDIR\maps"
  ;SetOutPath "$INSTDIR\maps"
  ;File /r "..\bin\maps\*.bsp" "..\bin\maps\*.wad"
  
  ; overviews
  CreateDirectory "$INSTDIR\overviews"
  SetOutPath "$INSTDIR\overviews"
  File /r "${BUILD_OUTPUT}\overviews\*.jpg"
  
  ; previews
  CreateDirectory "$INSTDIR\previews"
  SetOutPath "$INSTDIR\previews"
  File /r "${BUILD_OUTPUT}\previews\*.jpg"
  
  ;*** END INSTALL FILES ***
  
  ; start menu shortcuts
  CreateDirectory "$SMPROGRAMS\compLexity Demo Player"
  CreateShortCut "$SMPROGRAMS\compLexity Demo Player\compLexity Demo Player.lnk" "$INSTDIR\compLexity Demo Player.exe"
  CreateShortCut "$SMPROGRAMS\compLexity Demo Player\View Readme.lnk" "$INSTDIR\readme.txt"
  CreateShortCut "$SMPROGRAMS\compLexity Demo Player\View Licence.lnk" "$INSTDIR\copying.txt"
  CreateShortCut "$SMPROGRAMS\compLexity Demo Player\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  
  ; desktop shortcut
  CreateShortCut "$DESKTOP\compLexity Demo Player.lnk" "$INSTDIR\compLexity Demo Player.exe"
  
  ;Store installation folder
  WriteRegStr HKCU "Software\compLexity Demo Player" "" $INSTDIR

  ;Create uninstaller
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  
SectionEnd

;--------------------------------
;Uninstaller Section

Section "Uninstall"

  ; install files
  Delete "$INSTDIR\compLexity Demo Player.exe"
  Delete "$INSTDIR\compLexity Demo Player.exe.config"
  Delete "$INSTDIR\JsonExSerializer.dll"
  Delete "$INSTDIR\ICSharpCode.SharpZipLib.dll"
  Delete "$INSTDIR\ZedGraph.dll"
  Delete "$INSTDIR\readme.txt"
  Delete "$INSTDIR\copying.txt"
  Delete "$INSTDIR\Uninstall.exe"
  
  RMDir /r "$INSTDIR\config"
  RMDir /r "$INSTDIR\icons"
  ;RMDir /r "$INSTDIR\maps"
  RMDir /r "$INSTDIR\overviews"
  RMDir /r "$INSTDIR\previews"
  
  RMDir "$INSTDIR"

  ; shortcuts
  Delete "$SMPROGRAMS\compLexity Demo Player\compLexity Demo Player.lnk"
  Delete "$SMPROGRAMS\compLexity Demo Player\View Readme.lnk"
  Delete "$SMPROGRAMS\compLexity Demo Player\Uninstall.lnk"
  RMDir "$SMPROGRAMS\compLexity Demo Player"
  Delete "$DESKTOP\compLexity Demo Player.lnk"
  
  ; registry
  DeleteRegKey /ifempty HKCU "Software\compLexity Demo Player"
  
  ; remove file association
  DeleteRegKey HKCR "compLexity Demo Player"
  ReadRegStr $0 HKCR ".dem" ""
  
  StrCmp $0 "compLexity Demo Player" remove 0
  Return
  
  remove:
  DeleteRegKey HKCR ".dem"
SectionEnd
