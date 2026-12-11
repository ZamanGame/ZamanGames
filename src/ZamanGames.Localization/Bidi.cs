namespace ZamanGames.Localization;

/// <summary>
/// Unicode bidi isolation helpers. Any Latin identifier, path, version or number that is
/// embedded in an Arabic sentence goes through <see cref="Isolate"/> so the line keeps its
/// order on screen. This exists because mixed Arabic/Latin lines are the single most common
/// visual defect in an RTL desktop app.
/// </summary>
public static class Bidi
{
    public const char LeftToRightIsolate = '\u2066';
    public const char RightToLeftIsolate = '\u2067';
    public const char FirstStrongIsolate = '\u2068';
    public const char PopDirectionalIsolate = '\u2069';

    /// <summary>Wraps text so it is always laid out left-to-right inside a right-to-left sentence.</summary>
    public static string Isolate(string? text) =>
        string.IsNullOrEmpty(text)
            ? string.Empty
            : string.Concat(LeftToRightIsolate, text, PopDirectionalIsolate);

    /// <summary>Wraps text so it is always laid out right-to-left (Arabic) inside a left-to-right sentence.</summary>
    public static string IsolateRightToLeft(string? text) =>
        string.IsNullOrEmpty(text)
            ? string.Empty
            : string.Concat(RightToLeftIsolate, text, PopDirectionalIsolate);

    /// <summary>Joins Latin identifiers for display in an RTL sentence.</summary>
    public static string IsolateAll(IEnumerable<string> values) =>
        string.Join("، ", values.Select(Isolate));
}
