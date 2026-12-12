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
;
; THIS FILE IS SAVED AS UTF-8 WITH A BOM. Without the BOM, makensis reads the Arabic as ANSI and
; the installer shows mojibake on every Windows machine, not only under Wine.

Unicode true

; ICONFILE, BRANDBMP, HDRBMP, PUBDIR and OUTDIR are passed with -D by whoever runs makensis (see
; docs/BUILD_AND_RELEASE.md and the Windows CI step). A missing BRANDBMP shows up as an error inside
; MUI_WELCOMEPAGE_GUIINIT, which is exactly how the CI build first failed: it passed the icon but not
; the branding bitmaps.
!ifndef BRANDBMP
  !error "BRANDBMP is not defined: pass -DBRANDBMP=<path to assets\installer-welcome.bmp>"
!endif
!ifndef HDRBMP
  !error "HDRBMP is not defined: pass -DHDRBMP=<path to assets\installer-header.bmp>"
!endif
!ifndef ICONFILE
  !error "ICONFILE is not defined: pass -DICONFILE=<path to assets\zamangames.ico>"
!endif

!define APP_NAME "ZamanGames"
!define APP_NAME_AR "ألعاب زمان"
!define APP_VERSION "0.1.0"
!define APP_PUBLISHER "سنا للبرمجيات"
!define APP_EXE "ZamanGames.App.exe"
!define APP_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ZamanGames"
!define DATA_DIR "$LOCALAPPDATA\ZamanGames"

Name "${APP_NAME_AR} ${APP_VERSION}"
OutFile "${OUTDIR}\ZamanGames-Setup-${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\ZamanGames"
InstallDirRegKey HKCU "${APP_KEY}" "InstallLocation"
RequestExecutionLevel user
; A build with -DNOCOMPRESS is only for inspection: the compressed installer hides its own
; strings, so the Arabic cannot be checked in the file that actually ships.
!ifdef NOCOMPRESS
  SetCompress off
!else
  SetCompressor /SOLID lzma
!endif
; No branding line at the bottom: the logo is in the header, and the text sat on the divider line.
BrandingText " "

VIProductVersion "0.1.0.0"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "FileDescription" "${APP_NAME} installer"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "CompanyName" "Sana Software"
VIAddVersionKey "LegalCopyright" "GPL-3.0"

; The pages carry the program's own colours: the dark blue-black the app uses with white text.
; A stock grey wizard next to a dark program reads as two different products.
!define MUI_BGCOLOR "101820"
!define MUI_TEXTCOLOR "FFFFFF"

!define MUI_ICON "${ICONFILE}"
!define MUI_UNICON "${ICONFILE}"
!define MUI_WELCOMEFINISHPAGE_BITMAP "${BRANDBMP}"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "${HDRBMP}"

!include "LogicLib.nsh"
!include "MUI2.nsh"
!include "FileFunc.nsh"

Icon "${ICONFILE}"
UninstallIcon "${ICONFILE}"

!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "${APP_NAME_AR} - النسخة ${APP_VERSION}"
; Short lines on purpose: the welcome text control has a fixed width, and a long Arabic line is
; cut at the control's edge instead of wrapping. Every line here fits inside it.
!define MUI_WELCOMEPAGE_TEXT "منصة ألعاب زمان على الكمبيوتر.$\r$\n$\r$\nوهتثبت البرنامج في المجلد اللي تختاره،$\r$\nوتقدر تغيّره من الشاشة الجاية.$\r$\n$\r$\nبياناتك (الألعاب والحفظ والسجلات) بتتخزن$\r$\nفي مكان تاني، ومش بتتمسح مع الترقية ولا مع الإزالة."

!insertmacro MUI_PAGE_WELCOME

; The page header text is set here rather than left to the language file: the shipped Arabic
; translation writes "إختر" with a hamza on an imperative verb, and no override of the MUI string id
; reached the header.
!define MUI_PAGE_HEADER_TEXT "اختر موقع التثبيت"
!define MUI_PAGE_HEADER_SUBTEXT "اختار المجلد اللي هيتثبت فيه البرنامج."
!insertmacro MUI_PAGE_DIRECTORY

!define MUI_PAGE_HEADER_TEXT "تثبيت ألعاب زمان"
!define MUI_PAGE_HEADER_SUBTEXT "الرجاء الانتظار أثناء تثبيت البرنامج."
!define MUI_PAGE_CUSTOMFUNCTION_SHOW InstFilesShown
!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "${APP_NAME_AR} جاهز"
; The finish page's text control is short: the long version was cut off in the Windows screenshots
; and the line naming the data folder never appeared. Four short lines fit.
; The full path was a machine's own user name printed on the last page; the folder is named in
; words instead, and the uninstaller still says where the data stays.
!define MUI_FINISHPAGE_TEXT "تم التثبيت.$\r$\n$\r$\nبياناتك بتتخزن في مجلد بيانات المستخدم،$\r$\nومش بتتمسح مع الإزالة."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "افتح ${APP_NAME_AR} دلوقتي"
!define MUI_PAGE_HEADER_TEXT "ألعاب زمان جاهز"
!define MUI_PAGE_HEADER_SUBTEXT ""
!define MUI_PAGE_CUSTOMFUNCTION_SHOW FinishShown
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

; Arabic only, and first: a second language would turn the buttons back to English and drop the
; right-to-left layout on the pages that follow the first one.
!insertmacro MUI_LANGUAGE "Arabic"

; NSIS's shipped Arabic translation writes "إختر" and "إضغط" with a hamza on an imperative verb, and
; calls the install button "تنصيب". Loading a corrected copy of the file collides with MUI's own load,
; so every string the person actually sees is defined here instead. If a string is not listed below,
; it is one this installer never shows.
LangString ^DirText ${LANG_ARABIC} "هيتثبت $(^NameDA) في المجلد ده. عايز مجلد تاني؟ اضغط «عرض» واختار مجلد تاني."
LangString ^DirBrowseText ${LANG_ARABIC} "مجلد التثبيت"
LangString ^Extract ${LANG_ARABIC} "استخراج: "
LangString ^SpaceAvailable ${LANG_ARABIC} "المساحة المتوفرة: "
LangString ^SpaceRequired ${LANG_ARABIC} "المساحة المطلوبة: "
LangString ^NextBtn ${LANG_ARABIC} "التالي"
LangString ^BackBtn ${LANG_ARABIC} "السابق"
LangString ^CancelBtn ${LANG_ARABIC} "إلغاء"
LangString ^InstallBtn ${LANG_ARABIC} "تثبيت"
LangString ^CloseBtn ${LANG_ARABIC} "إنهاء"
LangString ^BrowseBtn ${LANG_ARABIC} "عرض..."
LangString ^UninstallBtn ${LANG_ARABIC} "إزالة"
LangString ${MUI_TEXT_DIRECTORY_TITLE} ${LANG_ARABIC} "اختر موقع التثبيت"
LangString ${MUI_TEXT_DIRECTORY_SUBTITLE} ${LANG_ARABIC} "اختار المجلد اللي هيتثبت فيه البرنامج."
LangString ${MUI_TEXT_INSTALLING_SUBTITLE} ${LANG_ARABIC} "الرجاء الانتظار أثناء تثبيت $(^NameDA)."

; The progress bar's colours, taken from the logo's own accent (#F2B543) rather than left at the
; system green. PBM_SETBARCOLOR is 0x409 and PBM_SETBKCOLOR is 0x2001; the colour is a COLORREF,
; which is 0x00BBGGRR, so the orange reads backwards.
Function InstFilesShown
  ; The details button said "إطار التفاصيل": a machine translation of "show details" that means
  ; nothing, over a file-by-file list that means nothing to the person installing. It is hidden, and
  ; the page is laid out again without it, because a page with one button alone in a corner reads as
  ; unfinished. The button is control 1027 on the page dialog - the number was 1026 before, which is
  ; why hiding it did nothing - and the page dialog is the #32770 child, not the outer window.
  FindWindow $R0 "#32770" "" $HWNDPARENT
  ${If} $R0 == 0
    StrCpy $R0 $HWNDPARENT
  ${EndIf}
  GetDlgItem $0 $R0 1027
  ${If} $0 != 0
    ShowWindow $0 ${SW_HIDE}
  ${EndIf}

  ; The page is left as NSIS lays it out. An attempt to widen the bar and put a sentence under it
  ; measured the wrong rectangle and drew the sentence clipped in a corner with the bar out of sight,
  ; which is worse than the plain page. The layout is redone from the bar's own rectangle next.
  ; During the install there is nothing to move forward to and nothing to go back to, so only Cancel
  ; is shown. The greyed-out Next and Back made it look like another step was waiting.
  GetDlgItem $0 $HWNDPARENT 1
  ShowWindow $0 ${SW_HIDE}
  GetDlgItem $0 $HWNDPARENT 3
  ShowWindow $0 ${SW_HIDE}

  ; The page dialog gets the program's colours, and the bar its accent. Both are controls of the
  ; #32770 page dialog, not of the outer window: looking for the details button on the outer window
  ; was why hiding it did nothing for two runs, and the bar's colour never took for the same reason.
  SetCtlColors $R0 0x00FFFFFF 0x00201810

  ; The file list is empty on this page - the button that would fill it is hidden above - and an
  ; empty list is the large black rectangle that made the page look unfinished.
  GetDlgItem $0 $R0 1016
  ${If} $0 != 0
    ShowWindow $0 ${SW_HIDE}
  ${EndIf}

  ; The status line keeps the page's colours.
  GetDlgItem $0 $R0 1006
  ${If} $0 != 0
    SetCtlColors $0 0x00FFFFFF 0x00201810
  ${EndIf}

  GetDlgItem $0 $R0 1004
  ${If} $0 != 0
    System::Call 'uxtheme::SetWindowTheme(i r0, w "", w "")'
    SendMessage $0 0x409 0 0x00356BFF   ; PBM_SETBARCOLOR, #FF6B35, the orange every screen uses
    SendMessage $0 0x2001 0 0x00201810  ; PBM_SETBKCOLOR, the same dark the page uses

    ; The page is laid out rather than left as NSIS pinned it: the bar runs across the middle of the
    ; dark area with a track that is visible even at zero, and the status line sits under it. The
    ; track was painted the page's own colour before, so an empty bar was invisible and the page
    ; looked broken.
    SendMessage $0 0x2001 0 0x00AAAAAA   ; PBM_SETBKCOLOR: a grey track, visible at any progress
    System::Call 'user32::GetClientRect(p $R0, @r1)'
    System::Call '*$1(i.r2, i.r3, i.r4, i.r5)'   ; the page: left, top, right, bottom
    IntOp $R1 $4 - 48                            ; the bar's width, 24 in from each edge
    IntOp $R2 $5 / 2                             ; the page's middle
    IntOp $R2 $R2 - 24                           ; a little above it
    System::Call 'user32::SetWindowPos(p $0, p 0, i 24, i r2, i r1, i 18, i 0x0014)'
    GetDlgItem $0 $R0 1006
    ${If} $0 != 0
      IntOp $R2 $R2 + 26
      System::Call 'user32::SetWindowPos(p $0, p 0, i 24, i r2, i r1, i 22, i 0x0014)'
    ${EndIf}
  ${EndIf}
FunctionEnd

Function FinishShown
  GetDlgItem $0 $HWNDPARENT 2
  ShowWindow $0 ${SW_HIDE}
  GetDlgItem $0 $HWNDPARENT 3
  ShowWindow $0 ${SW_HIDE}
FunctionEnd

Function .onInit
  ; An older copy is replaced in place, so the person keeps one program, not two.
  ReadRegStr $0 HKCU "${APP_KEY}" "InstallLocation"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
FunctionEnd

Section "Program" SEC_MAIN
  SectionIn RO

  ; Without this the line above the progress bar names the file being written (PresentationFramework.dll
  ; and so on), which tells a person nothing and makes the installer look unfinished.
  SetDetailsPrint none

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

  ; A silent uninstall never stops to ask: it keeps the data, which is the safe answer.
  IfSilent done
  IfFileExists "${DATA_DIR}\*.*" 0 done
  MessageBox MB_OKCANCEL|MB_ICONINFORMATION \
    "برنامج ${APP_NAME_AR} اتشال.$\r$\n$\r$\nبياناتك لسه موجودة في:$\r$\n${DATA_DIR}$\r$\n$\r$\nلو عايز تمسحها كمان، اختار موافق. لو مش متأكد، اختار إلغاء وهتفضل زي ما هي." \
    IDOK deleteData
  Goto done

  deleteData:
    RMDir /r "${DATA_DIR}"

  done:
SectionEnd
