; ZamanGames installer.
;
; Two things this script is careful about, because they are what a person notices:
;   1. Upgrading over an older copy replaces the program and leaves everything the person
;      made - games, saves, the database, the logs - exactly where it was.
;   2. Uninstalling removes the program only. The data folder is not touched, and the last
;      page says where it stays, so nothing disappears without a person deciding to delete it.
;
; The program goes under the user's own AppData, so installing needs no administrator rights.
; User data lives in %LOCALAPPDATA%\ZamanGames, which is outside the install folder on purpose:
; a folder that gets replaced on upgrade must not be the folder that holds saves.

Unicode true

!define APP_NAME "ZamanGames"
!define APP_NAME_AR "ألعاب زمان"
!define APP_VERSION "0.1.0"
!define APP_PUBLISHER "ZamanGames"
!define APP_EXE "ZamanGames.App.exe"
!define APP_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ZamanGames"
!define DATA_DIR "$LOCALAPPDATA\ZamanGames"

Name "${APP_NAME_AR} - ${APP_NAME} ${APP_VERSION}"
OutFile "${OUTDIR}\ZamanGames-Setup-${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\ZamanGames"
InstallDirRegKey HKCU "${APP_KEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${APP_NAME} ${APP_VERSION}"

VIProductVersion "0.1.0.0"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "FileDescription" "${APP_NAME} installer"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "CompanyName" "${APP_PUBLISHER}"
VIAddVersionKey "LegalCopyright" "GPL-3.0"

!define MUI_ICON "${ICONFILE}"
!define MUI_UNICON "${ICONFILE}"

!include "MUI2.nsh"

Icon "${ICONFILE}"
UninstallIcon "${ICONFILE}"
!include "FileFunc.nsh"

!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "${APP_NAME_AR} - ${APP_NAME} ${APP_VERSION}"
!define MUI_WELCOMEPAGE_TEXT "منصة ألعاب زمان على الكمبيوتر.$\r$\n$\r$\nهيتثبت البرنامج في مجلد تختاره، وتقدر تغيّره من الشاشة الجاية.$\r$\n$\r$\nبياناتك - الألعاب والحفظ والسجلات - بتتخزن في مكان تاني ومش بتتمسح لا مع الترقية ولا مع الإزالة."

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "${APP_NAME} جاهز"
!define MUI_FINISHPAGE_TEXT "تم التثبيت. تقدر تفتح البرنامج من الاختصار على سطح المكتب أو من قائمة ابدأ.$\r$\n$\r$\nبيانات المستخدم بتتخزن في:$\r$\n${DATA_DIR}"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "افتح ${APP_NAME} دلوقتي"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "Arabic"
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ; An older copy is replaced in place, so the person keeps one program, not two.
  ReadRegStr $0 HKCU "${APP_KEY}" "InstallLocation"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
FunctionEnd

Section "Program" SEC_MAIN
  SectionIn RO

  ; Files from a previous version that this version no longer ships would otherwise linger and
  ; run alongside the new ones. The data folder is not inside $INSTDIR, so this cannot touch it.
  RMDir /r "$INSTDIR"

  SetOutPath "$INSTDIR"
  File /r "${PUBDIR}\*.*"

  ; The uninstaller has to exist before the registry entry points at it.
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\إزالة ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortCut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}"

  WriteRegStr HKCU "${APP_KEY}" "DisplayName" "${APP_NAME_AR} (${APP_NAME})"
  WriteRegStr HKCU "${APP_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${APP_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKCU "${APP_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE}"
  WriteRegStr HKCU "${APP_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APP_KEY}" "UninstallString" "$\"$INSTDIR\Uninstall.exe$\""
  WriteRegStr HKCU "${APP_KEY}" "QuietUninstallString" "$\"$INSTDIR\Uninstall.exe$\" /S"
  WriteRegDWORD HKCU "${APP_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APP_KEY}" "NoRepair" 1

  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKCU "${APP_KEY}" "EstimatedSize" "$0"
SectionEnd

Section "Uninstall"
  ; The program, its shortcuts and its registry entry. Nothing else.
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\إزالة ${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"

  DeleteRegKey HKCU "${APP_KEY}"

  RMDir /r "$INSTDIR"

  ; Said out loud on the last page, not only in the script: a person who uninstalls has to know
  ; their games and saves are still on the disk, and where.
  ; A silent uninstall never stops to ask: it keeps the data, which is the safe answer.
  IfSilent done
  IfFileExists "${DATA_DIR}\*.*" 0 done
    MessageBox MB_OKCANCEL|MB_ICONINFORMATION \
      "برنامج ${APP_NAME} اتشال.$\r$\n$\r$\nبياناتك لسه موجودة في:$\r$\n${DATA_DIR}$\r$\n$\r$\nلو عايز تمسحها كمان، اختار موافق. لو مش متأكد، اختار إلغاء وهتفضل زي ما هي." \
      IDOK deleteData
  Goto done

  deleteData:
    RMDir /r "${DATA_DIR}"

  done:
SectionEnd
