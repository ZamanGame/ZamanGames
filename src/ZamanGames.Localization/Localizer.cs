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
        ["nav.cores"] = ("مدير الكورات", "Core Manager"),
        ["nav.controllers"] = ("مركز التحكم", "Controller Center"),
        ["nav.saves"] = ("مدير الحفظ", "Save Manager"),
        ["nav.settings"] = ("الإعدادات", "Settings"),
        ["home.subtitle"] = ("المرحلة 2 — الثيمات والترجمة", "Phase 2 - themes and localization"),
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
            "مفيش محاكي حقيقي متكامل لحد الآن — الحلقة متجربة على محوّل تطوير بس.",
            "No real engine is integrated yet - the pipeline is proven with a development adapter only."),
        ["footer.version"] = ("النسخة", "Version"),
        ["footer.log"] = ("السجل", "Log"),
        ["action.theme"] = ("الثيم", "Theme"),
        ["action.language"] = ("اللغة", "Language"),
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

    public string Format(string key, params object[] args) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, this[key], args);

    public static IReadOnlyCollection<string> AllKeys => Strings.Keys;
}
