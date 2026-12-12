namespace ZamanGames.Localization;

public enum AppLanguage
{
    Arabic = 0,
    English = 1,
}

/// <summary>
/// Arabic and English strings in one place. Arabic is the default. No user-facing string
/// may be written in a view; every view resolves text through this type.
/// </summary>
public sealed class Localizer
{
    private static readonly Dictionary<string, (string Ar, string En)> Strings = new(StringComparer.Ordinal)
    {
        ["app.name"] = ("ألعاب زمان", "ZamanGames"),
        ["app.tagline"] = ("مركز الألعاب الكلاسيكية والحديثة", "Your Ultimate Retro & Multi-Console Gaming Hub"),
        ["nav.home"] = ("الرئيسية", "Home"),
        ["nav.library"] = ("مكتبة الألعاب", "Game Library"),
        ["nav.consoles"] = ("الأجهزة", "Consoles"),
        ["nav.arcade"] = ("ألعاب الأركيد", "Arcade games"),
        ["nav.retro"] = ("زمن الألعاب", "The eras"),
        ["section.games"] = ("{0}", "{0}"),
        ["arcade.summary"] = ("ألعاب الأركيد في المكتبة: {0}", "Arcade games in the library: {0}"),
        ["eras.joiner"] = ("{0} على {1}", "{0} on {1}"),

        ["arcade.empty"] = ("مفيش ألعاب أركيد في المكتبة لسه", "No arcade games in the library yet"),
        ["retro.empty"] = ("المكتبة فاضية لسه، ضيف ألعاب الأول", "The library is empty; add games first"),
        ["settings.summary"] = ("اللغة والثيم ومكان البيانات. كل اختيار هنا بيغيّر حاجة فعلاً.", "Language, theme and where the data lives. Every choice here changes something real."),
        ["settings.language"] = ("اللغة", "Language"),
        ["settings.theme"] = ("الثيم", "Theme"),
        ["settings.data"] = ("مكان البيانات", "Where the data lives"),
        ["settings.dataHint"] = ("كل مجلد بيقول مكانه الحالي وكام ملف جواه، وتقدر تنقله من غير ما تفقد حاجة.", "Each folder shows where it is now and how many files it holds, and can be moved without losing anything."),
        ["settings.pathCores"] = ("الكورات", "Cores"),
        ["settings.pathSystem"] = ("ملفات النظام والفيرموير", "System files and firmware"),
        ["settings.pathBackups"] = ("النسخ الاحتياطية", "Backups"),
        ["settings.pathChange"] = ("تغيير", "Change"),
        ["settings.pathEntries"] = ("{0} عنصر — {1}", "{0} entries — {1}"),
        ["settings.pathCustom"] = ("مكان مختار", "chosen location"),
        ["settings.pathDefault"] = ("المكان الافتراضي", "default location"),
        ["settings.pathMoved"] = ("اتنقل: {0} → {1} ({2} عنصر).", "Moved: {0} → {1} ({2} entries)."),
        ["settings.pathReset"] = ("رجع للمكان الافتراضي: {0} ({1} عنصر).", "Back to the default location: {0} ({1} entries)."),
        ["settings.pathSame"] = ("ده نفس المكان الحالي.", "That is the current location."),
        ["settings.pathNotEmpty"] = ("المجلد اللي اخترته فيه ملفات. اختر مجلد فاضي عشان مفيش حاجة تتداخل.", "The folder you picked already has files. Pick an empty folder so nothing collides."),
        ["settings.pathFailed"] = ("النقل ما كملش، والمكان زي ما هو. اتأكد إن مفيش ملف مفتوح جوه المجلد.", "The move did not finish and the location is unchanged. Check that no file inside the folder is open."),
        ["settings.pathNotAbsolute"] = ("المسار لازم يكون كامل (من حرف القرص).", "The path has to be fully qualified, starting at a drive letter."),
        ["settings.pathEmpty"] = ("مفيش مسار.", "No path given."),
        ["settings.launch"] = ("تشغيل الألعاب", "Launching games"),
        ["settings.launchText"] = ("اللعبة بتفتح في نافذة اللعب الكاملة جوه البرنامج، وبتتقفل لما ترجع. مفيش نافذة تانية ولا تصغير.", "A game opens in the full play surface inside the program and closes when you come back. No second window and no minimising."),
        ["nav.storage"] = ("أماكن التخزين", "Storage locations"),
        ["nav.controllerCenter"] = ("مركز التحكم", "Controller centre"),
        ["library.allConsoles"] = ("كل الأجهزة", "All consoles"),
        ["controller.summary"] = ("الدراعات اللي البرنامج شافها، والخرايط الموجودة، والمنطقة الميتة لكل خريطة.", "The pads the app has seen, the mappings that exist, and the dead zone each one uses."),
        ["controller.devices"] = ("الدراعات", "Pads"),
        ["controller.noDevices"] = ("مافيش دراع متسجل لحد الآن. وصّل دراع وافتح الشاشة تاني، وهيتسجل باسمه.", "No pad recorded yet. Plug one in and open this screen again and it will be recorded under its own name."),
        ["controller.connected"] = ("متوصل", "connected"),
        ["controller.lastSeen"] = ("مش متوصل", "not connected"),
        ["controller.lastSeenAt"] = ("آخر مرة اتشاف:", "last seen:"),
        ["controller.maps"] = ("الخرايط", "Mappings"),
        ["controller.noMaps"] = ("مفيش خريطة دراع متسجلة. الخريطة القياسية بتكتب ترتيب الأزرار اللي كل الكورات بتفهمه.", "No controller mapping is recorded. The standard mapping writes the button order every core understands."),
        ["controller.createDefault"] = ("اكتب الخريطة القياسية", "Write the standard mapping"),
        ["controller.buttons"] = ("ترتيب الأزرار", "Button order"),
        ["controller.buttonsHint"] = ("دي أرقام الأزرار اللي الكورات بتستقبلها، من غير أي تغيير.", "These are the button numbers the cores accept, unchanged."),
        ["controller.buttonsCount"] = ("أزرار", "buttons"),
        ["controller.deadZone"] = ("المنطقة الميتة", "Dead zone"),
        ["cores.missing"] = ("الكورات اللي البرنامج بيدعمها ومش موجودة على الجهاز — نزّلها من السيرفر الرسمي:", "Cores the program supports that are not on this machine - download them from the official server:"),
        ["cores.download"] = ("تنزيل", "Download"),
        ["controller.selfCheck"] = ("افحص الدراع", "Check the pad"),
        ["controller.bindHint"] = ("اضغط عشان تربط الزرار ده بأول ضغطة على الدراع.", "Press to bind this action to the next button you press."),
        ["controller.binding"] = ("مستني ضغطة على الدراع…", "Waiting for a button on the pad…"),
        ["controller.bound"] = ("اتربط: {0} = {1}", "Bound: {0} = {1}"),
        ["controller.bindTaken"] = ("الزرار ده مستخدم لفعل تاني. جرّب زرار غيره.", "That button is already used by another action. Try another one."),
        ["controller.bindTimeout"] = ("مفيش ضغطة وصلت. المحاولة اتلغت وماربطتش حاجة.", "No button arrived. The capture was cancelled and nothing was bound."),
        ["controller.noPad"] = ("مفيش دراع متوصل، فالضغطة مش هتوصل. وصّل الدراع وافحص تاني.", "No pad is connected, so no press will arrive. Plug it in and check again."),
        ["controller.selfCheckHint"] = ("سطر واحد بيتقال عن الدراع اللي وصّله.", "One line about the pad that is plugged in."),
        ["controller.scopeGlobal"] = ("لكل حاجة", "everything"),
        ["controller.scopeConsole"] = ("لجهاز معيّن", "one console"),
        ["controller.scopeGame"] = ("للعبة دي", "this game"),
        ["nav.downloads"] = ("التنزيلات والمكونات", "Downloads and components"),
        ["downloads.summary"] = ("عناصر في قائمة التنزيل: {0}", "Items in the download list: {0}"),
        ["downloads.empty"] = ("مفيش تنزيلات. أي مكوّن بينزّل هيظهر هنا بتقدمه، وتقدر توقفه في أي وقت.", "No downloads. Anything the program fetches appears here with its progress, and you can stop it at any time."),
        ["downloads.queued"] = ("في الطابور", "Queued"),
        ["downloads.running"] = ("بينزّل دلوقتي", "Downloading now"),
        ["downloads.done"] = ("خلص", "Finished"),
        ["downloads.cancelled"] = ("اتوقف", "Stopped"),
        ["downloads.failed"] = ("فشل", "Failed"),
        ["downloads.cancel"] = ("إيقاف", "Stop"),
        ["nav.emulators"] = ("مدير المحاكيات", "Emulator manager"),
        ["emu.summary"] = ("المحركات اللي النسخة دي بتستهدفها: {0}", "Engines this version targets: {0}"),
        ["emu.empty"] = ("مفيش محركات مسجلة.", "No engines registered."),
        ["emu.installed"] = ("الكور موجود على الجهاز", "the core is on this machine"),
        ["emu.missing"] = ("الكور مش موجود على الجهاز", "the core is not on this machine"),
        ["emu.process"] = ("بيشتغل كتطبيق بنافذته — مش متكامل لسه", "runs as its own application - not integrated yet"),
        ["splash.preparing"] = ("بنجهّز بيانات البرنامج…", "Preparing the app's data…"),
        ["splash.library"] = ("بنقرا مكتبتك…", "Reading your library…"),
        ["saves.summary"] = ("ألعاب عندها ملفات حفظ على الجهاز: {0}", "Games with save files on this machine: {0}"),
        ["saves.empty"] = ("مفيش ملفات حفظ لسه. أول ما تلعب لعبة وتعمل حفظ، هتلاقي ملفها هنا بحجمه وتاريخه.", "No save files yet. Once a game saves, its file appears here with its size and date."),
        ["saves.battery"] = ("حفظ داخل اللعبة: {0}", "In-game save: {0}"),
        ["saves.state"] = ("حالة محفوظة: {0}", "Save state: {0}"),
        ["saves.kindNote"] = ("الحفظ داخل اللعبة والحالة المحفوظة نوعين مختلفين، وكل واحد مكتوب لوحده.", "An in-game save and a save state are different things, and each is listed as its own."),
        ["nav.about"] = ("عن البرنامج", "About"),
        ["about.summary"] = ("إصدار البرنامج ومكوناته ورخصها.", "This build, what it runs on, and the licences of what it uses."),
        ["about.version"] = ("الإصدار", "Version"),
        ["about.runtime"] = ("المنصة", "Runtime"),
        ["about.data"] = ("مجلد البيانات", "Data folder"),
        ["about.license"] = ("الرخصة", "License"),
        ["about.licenseValue"] = ("برنامج مجاني للاستخدام الشخصي؛ رخص المكونات الخارجية في ملف THIRD_PARTY_LICENSES.", "Free to use; third-party licences are listed in THIRD_PARTY_LICENSES."),
        ["about.credits"] = ("مكونات من مشاريع مفتوحة", "Built on open projects"),
        ["about.creditsText"] = ("الكورات بتشتغل بمحرك libretro ({0}). بلايستيشن بتقلع على {1}: بديل مفتوح المصدر برخصة MIT، حقوق (c) 2019 لمؤلفي PCSX-Redux، مصدره ⁨github.com/pcsx-redux/nugget⁩، ونص الرخصة مشحون مع البرنامج في ⁨firmware/OpenBIOS-LICENSE.txt⁩. الرسم بيمر بـ{2} عند الحاجة. أمثلة بلايستيشن الاختبارية من {3} (MIT).", "Cores run through libretro ({0}). PlayStation boots on {1}: an open-source replacement under the MIT licence, Copyright (c) 2019 PCSX-Redux authors, from github.com/pcsx-redux/nugget; the licence text ships with the program as firmware/OpenBIOS-LICENSE.txt. Drawing falls back to {2} where needed. The PlayStation test program comes from {3} (MIT)."),
        ["nav.favorites"] = ("المفضلة", "Favorites"),
        ["nav.recent"] = ("اللي اتلعب قريب", "Recently played"),
        ["favorites.summary"] = ("ألعاب علّمتها بنجمة: {0}", "Games you marked with a star: {0}"),
        ["favorites.empty"] = ("مفيش ألعاب في المفضلة لسه. علّم أي لعبة بنجمة من المكتبة وهتلاقيها هنا.", "No favourites yet. Star a game in the library and it appears here."),
        ["recent.summary"] = ("ألعاب اتلعب منها جلسة كاملة: {0}", "Games with a finished session: {0}"),
        ["recent.empty"] = ("مفيش جلسات لعب لسه. شغّل أي لعبة وهيظهر هنا بوقت اللعب.", "No sessions yet. Start a game and it appears here with how long you played."),
        ["recent.minutes"] = ("{0} دقيقة في آخر جلسة", "{0} minutes in the last session"),
        ["nav.cores"] = ("مدير الكورات", "Core Manager"),
        ["cores.title"] = ("الكورات المثبتة على الجهاز", "Cores installed on this machine"),
        ["cores.subtitle"] = ("كل كور بملفه وحجمه، والأنظمة اللي اتأكدت منه بجلسة حقيقية.", "Each core with its file and size, and the consoles a real session proved it on."),
        ["cores.empty"] = ("مفيش كورات على الجهاز لسه. حط ملفات الكورات في مجلد cores جوه بيانات البرنامج.", "No cores on this machine yet. Put the core files in the cores folder inside the app's data."),
        ["cores.proven"] = ("اتأكدت منه على {0} على ويندوز حقيقي", "Proved on {0} on native Windows"),
        ["cores.labOnly"] = ("مفيش تحقق على ويندوز ({0})", "No Windows verification ({0})"),
        ["cores.size"] = ("{0} ميجابايت", "{0} MB"),
        ["cores.unproven"] = ("مفيش أنظمة متحققة", "No consoles proved yet"),
        ["cores.selfCheckShort"] = ("بيفحص نفسه على جهازك…", "Checking itself on your machine…"),
        // The cause is established: Windows denies the core's request to change the execution context
        // of code it generated. The screen says that, and says nothing about changing any setting -
        // the user's protection is not the price of a game.
        ["cores.needsSecuritySetting"] = (
            "دريم كاست مش شغالة على الجهاز ده لأن ويندوز بيمنعها من تغيير سياق التنفيذ.",
            "Dreamcast does not run on this machine because Windows denies it the execution-context change it asks for."),
        ["cores.wineOnly"] = ("اتجرّب على Wine بس، مش على ويندوز أصلي", "Ran under Wine only, not on native Windows"),
        ["cores.nativeAndLab"] = ("{0}، بالإضافة إلى {1}", "{0}, plus {1}"),
        ["cores.count"] = ("عدد الكورات: {0}", "Installed cores: {0}"),
        ["nav.controllers"] = ("مركز التحكم", "Controller Center"),
        ["nav.saves"] = ("مدير الحفظ", "Save Manager"),
        ["nav.settings"] = ("الإعدادات", "Settings"),
        ["home.subtitle"] = ("المرحلة 2 — الثيمات والترجمة", "Phase 2 - themes and localization"),
        ["home.recent"] = ("آخر الألعاب", "Recent games"),
        ["card.games"] = ("الألعاب", "Games"),
        ["card.cores"] = ("الكورات المسجّلة", "Registered cores"),
        ["card.database"] = ("حالة قاعدة البيانات", "Database state"),
        ["db.created"] = ("اتعملت جديدة", "Created"),
        ["db.migrated"] = ("اتحدّثت", "Migrated"),
        ["db.ready"] = ("جاهزة", "Ready"),
        ["db.failed"] = ("مشكلة", "Problem"),
        ["system.state"] = ("حالة النظام", "System state"),
        ["system.coreApi"] = ("واجهة Zaman Core", "Zaman Core API"),
        ["system.cores"] = ("الكورات", "Cores"),
        ["system.dataRoot"] = ("بيانات المستخدم", "User data"),
        ["system.noEngine"] = (
            "مفيش كور مثبّت على الجهاز لحد الآن. افتح «مدير الكورات» ونزّل كور للجهاز اللي عندك، وبعدها الألعاب هتشتغل.",
            "No core is installed on this machine yet. Open Core manager and download a core for your console, and games will run."),
        ["footer.version"] = ("النسخة", "Version"),
        ["footer.log"] = ("السجل", "Log"),
        ["library.empty"] = ("مفيش ألعاب هنا لسه. اضغط «إضافة ألعاب» واختار المجلد اللي فيه ألعابك.", "No games here yet. Press Add games and choose the folder that holds them."),
        ["library.missingFile"] = ("الملف ناقص", "File missing"),
        ["library.sortTitleAsc"] = ("الاسم أ - ي", "Title A-Z"),
        ["library.sortTitleDesc"] = ("الاسم ي - أ", "Title Z-A"),
        ["library.sortConsole"] = ("الجهاز", "Console"),
        ["library.checkFiles"] = ("تحقق من الملفات", "Check files"),
        ["library.checkedFiles"] = ("اتفحص {0}، ناقص {1}.", "Checked {0}, missing {1}."),
        ["library.checkedFilesMoved"] = ("اتفحص {0}، ناقص {1}، ورجّعنا {2} من مكان تاني.", "Checked {0}, missing {1}, re-attached {2} from another location."),
        ["library.checkedFilesAmbiguous"] = ("وفيه {0} ليهم أكتر من نسخة، محتاجين اختيار يدوي.", "{0} have more than one copy and need a manual pick."),
        ["library.edit.titleRequired"] = ("اسم اللعبة مش ينفع يكون فاضي.", "The game title cannot be empty."),
        ["library.edit.titleTooLong"] = ("الاسم طويل أوي (الحد 200 حرف).", "That title is too long (200 characters max)."),
        ["library.edit.gameNotFound"] = ("اللعبة دي مش موجودة في المكتبة.", "That game is not in the library."),
        ["library.edit.artworkMissing"] = ("ملف الصورة مش موجود.", "The image file could not be found."),
        ["library.edit.artworkFormat"] = ("الصيغة مش مدعومة. استخدم PNG أو JPG أو WEBP أو BMP.", "Unsupported image format. Use PNG, JPG, WEBP or BMP."),
        ["details.title"] = ("تفاصيل اللعبة", "Game details"),
        ["details.nameLabel"] = ("اسم اللعبة", "Game title"),
        ["details.path"] = ("الملف", "File"),
        ["details.noCover"] = ("مفيش صورة غلاف", "No cover yet"),
        ["details.pickArtwork"] = ("أضف صورة غلاف", "Add a cover"),
        ["details.save"] = ("حفظ", "Save"),
        ["details.cancel"] = ("رجوع", "Back"),
        ["details.history"] = ("السجل", "History"),
        ["details.historyEmpty"] = ("لسه مااتجربتش من البرنامج. أول تشغيل حقيقي هيظهر هنا.", "Not played from the app yet. The first real launch will show up here."),
        ["details.historyLine"] = ("{0} — {1}", "{0} - {1}"),
        ["details.historyMinutes"] = ("{0} دقيقة", "{0} min"),
        ["details.historyOpen"] = ("من غير مدة (لسه مفتوح)", "no duration yet"),
        ["details.artworkSaved"] = ("الغلاف اتحفظ.", "Cover saved."),
        ["library.favoritesOnly"] = ("المفضلة بس", "Favorites only"),
        ["library.searchPlaceholder"] = ("ابحث عن لعبة", "Search a game"),
        ["library.addGames"] = ("إضافة ألعاب", "Add games"),
        ["library.scanning"] = ("بيفحص المجلد", "Scanning"),
        ["library.imported"] = ("اتضاف {0} لعبة، اتخطى {1} مكرر، و{2} ملف مش معروف جهازه.", "Added {0} games, skipped {1} duplicates, {2} files with an unknown system."),
        ["library.cancelScan"] = ("إلغاء الفحص", "Cancel scan"),
        ["library.scanCancelled"] = ("اتلغى الفحص. مفيش أي لعبة اتضافت.", "Scan cancelled. Nothing was added."),
        ["library.scanFailed"] = ("الفحص فشل: المجلد مش مقروء.", "Scan failed: the folder could not be read."),
        ["storage.title"] = ("أماكن التخزين", "Storage locations"),
        ["storage.open"] = ("أماكن التخزين", "Storage locations"),
        ["storage.empty"] = ("مفيش أماكن تخزين مسجّلة. ضيف مجلد ألعاب.", "No storage locations yet. Add a games folder."),
        ["storage.addFolder"] = ("إضافة مجلد", "Add folder"),
        ["storage.remove"] = ("إزالة", "Remove"),
        ["storage.setPrimary"] = ("تعيين كأساسي", "Set as primary"),
        ["storage.scanAll"] = ("فحص الكل", "Scan all"),
        ["storage.available"] = ("متاح", "Available"),
        ["storage.unavailable"] = ("غير متاح", "Unavailable"),
        ["storage.primary"] = ("أساسي", "Primary"),
        ["storage.gameCount"] = ("{0} لعبة", "{0} games"),
        ["consoles.summary"] = ("{0} جهاز معروف، منهم {1} عندهم ألعاب في مكتبتك.", "{0} systems known, {1} of them hold games in your library."),
        ["consoles.gameCount"] = ("{0} لعبة", "{0} games"),
        ["consoles.noGames"] = ("مفيش ألعاب", "no games"),
        ["consoles.status.supported"] = ("مدعوم", "Supported"),
        ["consoles.status.inDevelopment"] = ("قيد التطوير", "In development"),
        ["consoles.status.experimental"] = ("تجريبي", "Experimental"),
        ["consoles.status.planned"] = ("مخطط", "Planned"),
        ["diag.title"] = ("مركز التحكم", "Control center"),
        ["diag.ok"] = ("تمام", "OK"),
        ["diag.warning"] = ("تحذير", "Warning"),
        ["diag.failed"] = ("فشل", "Failed"),
        ["diag.summary"] = ("{0} فحص: تمام {1}، تحذير {2}، فشل {3}.", "{0} checks: {1} ok, {2} warnings, {3} failed."),
        ["diag.rerun"] = ("إعادة الفحص", "Run again"),
        ["diag.displayCheck"] = (
            "فحص العرض: نمط اختبار بيمر من نفس مسار تحويل الإطارات اللي الكور الحقيقي هيستخدمه. ده مش لعبة ولا كور، ده بس إثبات إن الرسم شغال.",
            "Display self-check: a test pattern through the same frame conversion a real core will use. Not a game and not a core, only proof that drawing works."),
        ["diag.hint"] = (
            "الفحص ده بيرسم نمط اختبار جوه البرنامج نفسه: بيقول إن الرسم شغال، مش إن لعبة اشتغلت. تشغيل اللعبة الحقيقي بيحصل من مكتبة الألعاب على الكور المثبّت.",
            "This check draws a test pattern inside the program itself: it proves drawing works, not that a game ran. A real game runs from the library on an installed core."),
        ["diag.dataRootWritable"] = ("مجلد البيانات قابل للكتابة", "Data folder is writable"),
        ["diag.dataRootMissing"] = ("مجلد البيانات مش موجود", "Data folder is missing"),
        ["diag.dataRootReadOnly"] = ("مجلد البيانات مش قابل للكتابة", "Data folder is not writable"),
        ["diag.databaseOk"] = ("قاعدة البيانات شغالة، ألعاب: {0}", "Database is working, games: {0}"),
        ["diag.databaseFailed"] = ("قاعدة البيانات مش شغالة: {0}", "Database is not working: {0}"),
        ["diag.roots"] = ("أماكن التخزين المسجلة: {0}", "Registered storage locations: {0}"),
        ["diag.noRoots"] = ("مفيش أماكن تخزين مسجلة", "No storage locations registered"),
        ["diag.rootsMissing"] = ("أماكن مش موصولة: {0}", "Not reachable: {0}"),
        ["diag.coresFolder"] = ("مجلد الكورات: {0}", "Cores folder: {0}"),
        ["diag.coresFolderMissing"] = ("مجلد الكورات مش موجود: {0}", "Cores folder is missing: {0}"),
        ["diag.coresFound"] = ("كورات libretro: {0}", "libretro cores: {0}"),
        ["diag.coresNone"] = ("مفيش كورات libretro في المجلد", "No libretro cores in that folder"),
        ["diag.unknownFiles"] = ("ملفات تانية في مجلد الكورات: {0}", "Other files in the cores folder: {0}"),
        ["diag.coresVerified"] = ("كورات متحقق منها: {0}", "Verified cores: {0}"),
        ["diag.coreUnverified"] = ("كور مش متحقق منه: {0}", "Core that did not verify: {0}"),
        ["details.play"] = ("تشغيل", "Play"),
        ["play.stop"] = ("إيقاف", "Stop"),
        ["play.hint"] = (
            "الأسهم للحركة. زر A على المفتاح X، وزر B على المفتاح Z، وزر Y على المفتاح A، وزر X على المفتاح S، وEnter للبدء، وQ وW للأزرار العلوية",
            "Arrows to move. A on X, B on Z, Y on A, X on S, Enter to start, Q and W for the shoulders"),
        ["play.hint.nintendo"] = (
            "الأسهم للحركة. زر A على المفتاح X، وزر B على المفتاح Z، وEnter للبدء",
            "Arrows to move. A on X, B on Z, Enter to start"),
        ["play.hint.snes"] = (
            "الأسهم للحركة. زر A على المفتاح X، وزر B على المفتاح Z، وزر Y على المفتاح A، وزر X على المفتاح S، وEnter للبدء",
            "Arrows to move. A on X, B on Z, Y on A, X on S, Enter to start"),
        ["play.hint.sega"] = (
            "الأسهم للحركة. زر A على المفتاح Z، وزر B على المفتاح X، وزر C على المفتاح A، وEnter للبدء",
            "Arrows to move. A on Z, B on X, C on A, Enter to start"),
        ["play.frames"] = ("الإطارات: {0}", "Frames: {0}"),
        ["play.rate"] = ("السرعة: {0} إطار/ثانية من {1}", "Rate: {0} of {1} fps"),
        ["play.audio"] = ("الصوت: اتشغّل {0}، اتسقط {1}", "Audio: {0} played, {1} dropped"),
        ["play.slot"] = ("الخانة {0}", "Slot {0}"),
        ["play.slotEmpty"] = ("فاضي", "empty"),
        ["play.slotInfo"] = ("{0} · {1} بايت", "{0} · {1} bytes"),
        ["play.deleteState"] = ("مسح الحالة", "Delete state"),
        ["play.stateDeleted"] = ("اتمسحت الحالة", "State deleted"),
        ["play.controlsGlobal"] = ("التحكم: الخريطة العامة", "Controls: the global mapping"),
        ["play.controlsConsole"] = ("التحكم: خريطة الجهاز", "Controls: the console mapping"),
        ["play.controlsGame"] = ("التحكم: خريطة اللعبة", "Controls: this game's mapping"),
        ["play.controlsDefault"] = ("التحكم: الخريطة الافتراضية", "Controls: the built-in default"),
        ["play.saveState"] = ("حفظ الحالة", "Save state"),
        ["play.loadState"] = ("تحميل الحالة", "Load state"),
        ["play.stateSaved"] = ("اتحفظت الحالة: {0}", "State saved: {0}"),
        ["play.stateLoaded"] = ("اتحمّلت الحالة", "State loaded"),
        ["play.stateNone"] = ("مفيش حالة محفوظة لسه", "No saved state yet"),
        ["play.stateFailed"] = ("الحالة مش اتحفظت: {0}", "The state was not saved: {0}"),
        ["play.audioNoDevice"] = ("الصوت: مفيش جهاز صوت على الجهاز ده", "Sound: there is no audio device on this machine"),
        ["play.audioUnavailable"] = ("الصوت: مخرج غير متاح ({0})", "Audio: output not available ({0})"),
        ["play.coreCrashed"] = (
            "كور {0} وقع قبل ما اللعبة تبدأ ({1})، والبرنامج فضل شغال. جرّب كور تاني أو راجع مدير الكورات",
            "The {0} core crashed before the game started ({1}). The app is still running - try another core."),
        ["preflight.ended"] = (
            "الكور قفل نفسه قبل ما اللعبة تتحمّل",
            "the core ended before it loaded the game"),
        ["preflight.timeout"] = (
            "الكور خد وقت أطول من المسموح وهو بيحمّل اللعبة",
            "the core took too long to load the game"),
        ["preflight.refused"] = (
            "الكور رفض اللعبة دي",
            "the core refused this game"),
        ["preflight.died"] = (
            "الكور قفل فجأة وهو بيحمّل اللعبة",
            "the core stopped suddenly while loading the game"),
        ["preflight.needsGraphics"] = (
            "الكور ده محتاج سياق رسومات OpenGL والنسخة دي مش بتوفره لسه",
            "this core needs an OpenGL context, and this build does not provide one yet"),
        ["preflight.startFailed"] = (
            "البرنامج ما قدرش يشغّل الكور",
            "the app could not start the core"),
        ["play.coreNeedsGraphics"] = (
            "كور {0} محتاج سياق رسومات OpenGL، والنسخة دي لسه مش بتوفره، فمش بيشغّل اللعبة. لسه مش مدعوم",
            "the {0} core needs an OpenGL context and this build does not provide one yet, so it cannot run the game"),
        ["play.biosMissing"] = (
            "{0} محتاج ملفات BIOS عشان يشتغل. حطّها في المجلد: {1} — الملفات الناقصة: {2}",
            "{0} needs BIOS files to run. Put them in: {1} - missing: {2}"),
        ["play.noCore"] = ("مفيش كور لده لسه: {0}", "No core for this yet: {0}"),
        ["play.noCore.system"] = ("مفيش كور لجهاز «{0}» في مجلد الكورات", "No core for {0} in the cores folder"),
        ["play.noCore.folder"] = ("مجلد الكورات مش موجود: {0}", "The cores folder is not there: {0}"),
        ["play.noCore.noSystem"] = ("اللعبة مش مربوطة بجهاز، فمفيش كور ياخدها", "The game is not linked to a system, so no core can take it"),
        ["play.failed"] = ("التشغيل فشل: {0}", "The launch failed: {0}"),
        ["diag.inputMap"] = ("أزرار مربوطة: {0}", "Mapped keys: {0}"),
        ["diag.audioOk"] = ("مخرج الصوت شغال، المعدل: {0}", "Audio output is working, rate: {0}"),
        ["diag.audioUnavailable"] = ("مخرج الصوت مش متاح: {0}", "Audio output is not available: {0}"),
        ["diag.audioNotProbed"] = ("مخرج الصوت ماتجربش", "Audio output was not tried"),
        ["diag.inputTitle"] = ("اختبار الإدخال", "Input test"),
        ["diag.inputHint"] = (
            "دوس أي زرار من أزرار اللعب واسمه يظهر هنا",
            "Press any pad key and its name appears here"),
        ["diag.inputNone"] = ("مفيش زرار مضغوط", "Nothing pressed"),
        ["diag.inputPressed"] = ("مضغوط: {0}", "Pressed: {0}"),
        ["diag.diskFree"] = ("مساحة فاضية: {0} جيجا", "Free space: {0} GB"),
        ["diag.diskLow"] = ("المساحة الفاضية قليلة: {0} جيجا", "Low free space: {0} GB"),
        ["diag.diskUnknown"] = ("مساحة القرص مش معروفة", "Disk space is unknown"),
        ["diag.libraryOk"] = ("كل ملفات المكتبة موجودة", "Every library file is present"),
        ["diag.libraryMissing"] = ("ألعاب ملفاتها ناقصة: {0}", "Games with a missing file: {0}"),
        ["storage.added"] = ("اتضاف المكان: {0}", "Location added: {0}"),
        ["storage.duplicate"] = ("المكان ده متسجل بالفعل.", "That folder is already tracked."),
        ["storage.notADirectory"] = ("المجلد مش موجود على الجهاز.", "That folder does not exist."),
        ["storage.checked"] = ("اتفحص {0} مكان: متاح {1}، غير متاح {2}.", "Checked {0} locations: {1} available, {2} not reachable."),
        ["storage.scanned"] = ("اتفحص {0} مكان: جديد {1}، مكرر {2}، غير معروف {3}.", "Scanned {0} locations: {1} new, {2} duplicates, {3} unknown system."),
        ["storage.scanning"] = ("بيفحص أماكن التخزين", "Scanning storage locations"),
        ["storage.scanCancelled"] = ("اتلغى الفحص. مفيش حاجة اتضافت.", "Scan cancelled. Nothing was added."),
        ["storage.unreachable"] = ("أماكن مش موصولة: {0}", "Not reachable: {0}"),
        ["storage.hint"] = (
            "المكان الأساسي هو اللي بيتحفظ فيه أي ملف جديد. مكان على قرص خارجي مش موصول بيفضل متسجل ومش بيتمسح، وألعابه بترجع أول ما القرص يرجع.",
            "The primary location receives new files. A location on an unplugged drive stays recorded and is never deleted; its games come back as soon as the drive does."),
        ["firstrun.step1.title"] = ("اللغة", "Language"),
        ["firstrun.step1.hint"] = ("اختار لغة البرنامج. تقدر تغيّرها بعدين من الإعدادات.", "Choose the app language. You can change it later in settings."),
        ["firstrun.step2.title"] = ("الثيم", "Theme"),
        ["firstrun.step2.hint"] = ("اختار شكل البرنامج. التبديل فوري ومن غير إعادة تشغيل.", "Pick the look. It switches instantly, no restart."),
        ["firstrun.step3.title"] = ("مكان الألعاب", "Games folder"),
        ["firstrun.step3.hint"] = ("حدد المجلد اللي فيه ألعابك. مش لازم يكون على القرص C.", "Choose the folder that holds your games. It does not have to be on drive C."),
        ["firstrun.step4.title"] = ("جاهز", "Ready"),
        ["firstrun.step4.hint"] = ("راجع اختياراتك، وبعد كده نقدر نبدأ.", "Review your choices, then we can start."),
        ["firstrun.language.arabic"] = ("العربية", "Arabic"),
        ["firstrun.language.english"] = ("English", "English"),
        ["firstrun.gamesRoot"] = ("مجلد الألعاب", "Games folder"),
        ["firstrun.browse"] = ("اختار مجلد", "Browse"),
        ["firstrun.back"] = ("السابق", "Back"),
        ["firstrun.next"] = ("التالي", "Next"),
        ["firstrun.finish"] = ("ابدأ", "Start"),
        ["firstrun.summary"] = (
            "اللغة: {0}\nالثيم: {1}\nمجلد الألعاب: {2}",
            "Language: {0}\nTheme: {1}\nGames folder: {2}"),
        ["action.theme"] = ("الثيم", "Theme"),
        ["action.language"] = ("اللغة", "Language"),
    };

    private static readonly Dictionary<string, (string ArOne, string ArTwo, string ArFew, string ArMany, string EnOne, string EnMany)> Nouns =
        new(StringComparer.Ordinal)
        {
            ["games"] = ("لعبة واحدة", "لعبتان", "ألعاب", "لعبة", "game", "games"),
            ["consoles"] = ("جهاز واحد", "جهازان", "أجهزة", "جهاز", "console", "consoles"),
            ["systems"] = ("نظام واحد", "نظامين", "أنظمة", "نظام", "console", "consoles"),
            ["checks"] = ("فحص مختبري واحد", "فحصين مختبريين", "فحوصات مخبرية", "فحص مختبري", "lab check", "lab checks"),
            ["seconds"] = ("ثانية واحدة", "ثانيتان", "ثواني", "ثانية", "second", "seconds"),
            ["minutes"] = ("دقيقة واحدة", "دقيقتان", "دقائق", "دقيقة", "minute", "minutes"),
            ["hours"] = ("ساعة واحدة", "ساعتان", "ساعات", "ساعة", "hour", "hours"),
        };

    public Localizer(AppLanguage language) => Language = language;

    public AppLanguage Language { get; }

    public bool RightToLeft => Language == AppLanguage.Arabic;

    public string this[string key]
    {
        get
        {
            if (!Strings.TryGetValue(key, out var pair))
            {
                throw new KeyNotFoundException($"Missing localized string '{key}'.");
            }

            return Language == AppLanguage.Arabic ? pair.Ar : pair.En;
        }
    }

    /// <summary>
    /// A counted phrase in the language's own grammar. Arabic does not take a number and a plural
    /// noun side by side: one takes the singular, two takes the dual, three to ten takes the broken
    /// plural and eleven and above goes back to the singular. Writing "6 لعبة" is wrong Arabic, and
    /// a screen the user reads has to be right.
    /// </summary>
    public string Count(string noun, int count)
    {
        var words = Nouns.TryGetValue(noun, out var pair)
            ? pair
            : throw new KeyNotFoundException($"Unknown counted noun '{noun}'.");

        if (Language != AppLanguage.Arabic)
        {
            return $"{count} {(count == 1 ? words.EnOne : words.EnMany)}";
        }

        return count switch
        {
            1 => words.ArOne,
            2 => words.ArTwo,
            >= 3 and <= 10 => $"{count} {words.ArFew}",
            _ => $"{count} {words.ArMany}",
        };
    }

    private const string ArabicIndicDigits = "٠١٢٣٤٥٦٧٨٩";

    /// <summary>
    /// The digits a screen shows. .NET's own Arabic culture keeps Latin digits and only swaps the
    /// decimal separator, so an Arabic screen would mix "5" with Arabic text; this puts every digit
    /// in the same script the rest of the line is written in.
    /// </summary>
    /// <summary>
    /// A counted noun in the form the number takes. Arabic changes the noun with the count - one
    /// عنصر, two عنصرين, three to ten عناصر, eleven and up عنصرًا - so a single "{0} عنصر" reads
    /// wrong for almost every number a real library has.
    /// </summary>
    /// <summary>
    /// Every number a screen shows goes through here, so the digits are the script of the interface
    /// and not whatever the culture happened to pick. One place, every screen.
    /// </summary>
    public string Number(long value) =>
        Digits(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    /// A number with a fractional part. Two things go wrong in a right-to-left line: the digits are
    /// reordered around the separator, and the separator itself is the wrong character. The Arabic
    /// decimal separator is U+066B, and the whole number is wrapped in a left-to-right embedding so
    /// it is laid out as one run wherever it appears.
    /// </summary>
    public string Number(double value, int decimals)
    {
        var text = value.ToString(
            "F" + decimals.ToString(System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.CultureInfo.InvariantCulture);

        if (Language != AppLanguage.Arabic)
        {
            return text;
        }

        var arabic = text.Replace('.', '\u066B');
        return "\u202A" + Digits(arabic) + "\u202C";
    }

    /// <summary>
    /// A counted noun with the form the number takes. Arabic changes the noun with the count, so a
    /// single "{0} شيء" is wrong for almost every number a real screen shows.
    /// </summary>
    public string Count(int count, string one, string two, string few, string many)
    {
        if (Language != AppLanguage.Arabic)
        {
            return count == 1 ? $"1 {one}" : $"{count} {(count == 0 ? many : few)}";
        }

        return count switch
        {
            0 => "مفيش " + few,
            1 => one,
            2 => two,
            >= 3 and <= 10 => Number(count) + " " + few,
            _ => Number(count) + " " + many,
        };
    }

    public string Entries(int count)
    {
        return Count(count, "عنصر واحد", "عنصرين", "عناصر", "عنصرًا");
    }

    public string Digits(string text)
    {
        if (Language != AppLanguage.Arabic || string.IsNullOrEmpty(text))
        {
            return text;
        }

        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var ch in text)
        {
            builder.Append(ch is >= '0' and <= '9' ? ArabicIndicDigits[ch - '0'] : ch);
        }

        return builder.ToString();
    }

    public string Format(string key, params object[] args) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, this[key], args);

    public static IReadOnlyCollection<string> AllKeys => Strings.Keys;
}
