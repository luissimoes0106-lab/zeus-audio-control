Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

!ifndef APP_DIR
!define APP_DIR "../dist/portable"
!endif
!ifndef APP_VERSION
!define APP_VERSION "0.15.0"
!endif
!ifndef OUTPUT
!define OUTPUT "../dist/ZEUS-Audio-Control-Beta-${APP_VERSION}-Setup-x64.exe"
!endif

Name "ZEUS Audio Control Beta ${APP_VERSION}"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\ZEUS Audio Control Beta 0.7"
RequestExecutionLevel user
!define MUI_ICON "../src/ZeusAudioControl/Zeus.ico"
!define MUI_UNICON "../src/ZeusAudioControl/Zeus.ico"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ZeusAudioControlBeta07"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"

; VB-CABLE padrao da VB-Audio (www.vb-cable.com), donationware. O ZEUS nao
; embute o driver: com o componente abaixo marcado, o instalador baixa o
; pacote oficial as-is do site da VB-Audio, confere o SHA-256 e abre o
; setup oficial elevado (um prompt de administrador). Variantes A+B/C+D
; nunca sao baixadas nem instaladas.
!define VBCABLE_URL "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip"
!define VBCABLE_SHA256 "bc44e8974191a5a2427d6c979e2dab08dbb09925f3f435dfa2f0ba3e45b6eb90"

!define MUI_WELCOMEPAGE_TEXT "O ZEUS ja vem configurado: perfis, equalizacao e Smart Voice de referencia aplicados na primeira abertura.$\r$\n$\r$\nPara a rota de microfone pronta (Discord/CS2), o componente VB-CABLE baixa o driver oficial da VB-Audio (www.vb-cable.com, donationware -- doacoes bem-vindas) e abre o setup dela. Se o CABLE Input/Output nao aparecer apos instalar, reinicie o Windows uma vez."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "../LICENSE"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TEXT "ZEUS instalado e configurado.$\r$\n$\r$\nNa primeira abertura, confirme os endpoints da rota (microfone -> CABLE Input). No Discord/CS2, escolha CABLE Output como entrada de voz (no Discord, perfil Estudio).$\r$\n$\r$\nSe o VB-CABLE acabou de ser instalado e o CABLE Input/Output nao aparecer, reinicie o Windows."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"
!insertmacro MUI_LANGUAGE "English"

Var SkipVbCable

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Windows x64 is required."
    Abort
  ${EndIf}
  StrCpy $SkipVbCable "0"
  ${GetOptions} $CMDLINE "/NOVBCABLE" $0
  ${IfNot} ${Errors}
    StrCpy $SkipVbCable "1"
  ${EndIf}
FunctionEnd

Section "ZEUS Audio Control" SecZeus
  SectionIn RO
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File "${APP_DIR}/ZeusAudioControl.exe"
  ; RNNoise (BSD-3-Clause): reducao de ruido por IA do Smart Voice.
  File /nonfatal "${APP_DIR}/rnnoise.dll"
  File "../LICENSE"
  SetOutPath "$INSTDIR\licenses"
  File "../licenses/*.txt"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  Delete "$SMPROGRAMS\ZEUS Audio Control Beta 0.5.lnk"
  Delete "$DESKTOP\ZEUS Audio Control Beta 0.5.lnk"
  Delete "$SMPROGRAMS\ZEUS Audio Control.lnk"
  Delete "$DESKTOP\ZEUS Audio Control.lnk"
  CreateShortCut "$SMPROGRAMS\ZEUS Audio Control.lnk" "$INSTDIR\ZeusAudioControl.exe" "" "$INSTDIR\ZeusAudioControl.exe" 0
  CreateShortCut "$DESKTOP\ZEUS Audio Control.lnk" "$INSTDIR\ZeusAudioControl.exe" "" "$INSTDIR\ZeusAudioControl.exe" 0
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "ZEUS Audio Control Beta ${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}-beta"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\ZeusAudioControl.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  ; 0.15.0: iniciar com o Windows desde a instalacao/atualizacao (antes so
  ; pelo checkbox manual; Luis reiniciou e o ZEUS nao abriu). Se a pessoa
  ; desmarcar no app, a preferencia salva remove a chave na proxima abertura.
  WriteRegStr HKCU "${RUN_KEY}" "ZeusAudioControlBeta07" '"$INSTDIR\ZeusAudioControl.exe"' 
SectionEnd

Section "VB-CABLE (VB-Audio) - rota pronta" SecVbCable
  ; Instalacao silenciosa ou /NOVBCABLE: nunca baixar nem pedir elevacao
  ; sem o usuario ver (CI e instalacoes automatizadas usam /NOVBCABLE).
  ${If} $SkipVbCable == "1"
  ${OrIf} ${Silent}
    DetailPrint "VB-CABLE: pulado (/NOVBCABLE ou instalacao silenciosa)."
    Return
  ${EndIf}
  ; Ja instalado? Servico do driver ou pasta oficial presente = nao mexe.
  SetRegView 64
  ReadRegStr $0 HKLM "SYSTEM\CurrentControlSet\Services\VBAudioVACMME" "ImagePath"
  SetRegView default
  ${If} $0 != ""
  ${OrIf} ${FileExists} "$PROGRAMFILES64\VB\CABLE\VBCABLE_ControlPanel.exe"
    DetailPrint "VB-CABLE ja esta instalado. Nada a fazer."
    Return
  ${EndIf}
  DetailPrint "Baixando o VB-CABLE oficial da VB-Audio (donationware, www.vb-cable.com)..."
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "install-vbcable.ps1"
  nsExec::ExecToLog 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PLUGINSDIR\install-vbcable.ps1" -Url "${VBCABLE_URL}" -Sha256 "${VBCABLE_SHA256}"'
  Pop $1
  ${If} $1 == "0"
    DetailPrint "VB-CABLE instalado pelo setup oficial da VB-Audio."
  ${Else}
    ; Falha do driver nunca trava o ZEUS: avisa e segue instalado.
    DetailPrint "VB-CABLE nao foi instalado (codigo $1). O ZEUS foi instalado normalmente."
    MessageBox MB_ICONEXCLAMATION "O VB-CABLE nao foi instalado (codigo $1), mas o ZEUS foi instalado normalmente.$\r$\n$\r$\nSem o VB-CABLE a rota de microfone para Discord/CS2 nao funciona. Voce pode instalar depois pelo site oficial: https://vb-audio.com/Cable/ (donationware) e reiniciar o Windows." /SD IDOK
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecZeus} "Aplicativo ZEUS, ja configurado na primeira abertura (perfis, EQ e Smart Voice de referencia)."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecVbCable} "Baixa o VB-CABLE padrao oficial da VB-Audio (www.vb-cable.com, donationware -- doacoes bem-vindas), confere o SHA-256 e abre o setup oficial. Necessario para a rota de microfone pronta no Discord/CS2. Desmarque se ja tiver um cabo virtual."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  SetShellVarContext current
  ClearErrors
  Delete "$INSTDIR\ZeusAudioControl.exe"
  ${If} ${Errors}
    ${If} ${FileExists} "$INSTDIR\ZeusAudioControl.exe"
      MessageBox MB_ICONSTOP "Close ZEUS Audio Control from the system tray and retry." /SD IDOK
      SetErrorLevel 1
      Abort
    ${EndIf}
  ${EndIf}
  ReadRegStr $0 HKCU "${RUN_KEY}" "ZeusAudioControlBeta07"
  ${If} $0 == '"$INSTDIR\ZeusAudioControl.exe"'
    DeleteRegValue HKCU "${RUN_KEY}" "ZeusAudioControlBeta07"
  ${EndIf}
  Delete "$SMPROGRAMS\ZEUS Audio Control.lnk"
  Delete "$DESKTOP\ZEUS Audio Control.lnk"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\licenses\NAudio.txt"
  Delete "$INSTDIR\licenses\VB-Audio.txt"
  Delete "$INSTDIR\licenses\dotnet-runtime.txt"
  Delete "$INSTDIR\licenses\dotnet-desktop.txt"
  Delete "$INSTDIR\licenses\dotnet-third-party.txt"
  RMDir "$INSTDIR\licenses"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  ; VB-CABLE nao e removido: e um driver da VB-Audio que outros
  ; aplicativos podem estar usando. Remova pelo setup oficial, se quiser.
SectionEnd
