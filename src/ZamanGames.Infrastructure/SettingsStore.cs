using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Infrastructure;

/// <summary>Key/value settings plus the two singleton settings rows (theme, language).</summary>
public sealed class SettingsStore
{
    private readonly ZamanDbContext _db;

    public SettingsStore(ZamanDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var row = await _db.ApplicationSettings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Key == key, cancellationToken).ConfigureAwait(false);
        return row?.Value;
    }

    public async Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var row = await _db.ApplicationSettings
            .FirstOrDefaultAsync(x => x.Key == key, cancellationToken).ConfigureAwait(false);

        if (row is null)
        {
            _db.ApplicationSettings.Add(new ApplicationSetting { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
            row.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<string> GetThemeAsync(CancellationToken cancellationToken = default)
    {
        var row = await _db.ThemeSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row?.ThemeId ?? "cyber-gaming";
    }

    public async Task SetThemeAsync(string themeId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        var row = await _db.ThemeSettings.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            _db.ThemeSettings.Add(new ThemeSetting { Id = 1, ThemeId = themeId });
        }
        else
        {
            row.ThemeId = themeId;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(string Language, bool RightToLeft)> GetLanguageAsync(CancellationToken cancellationToken = default)
    {
        var row = await _db.LanguageSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? ("ar", true) : (row.Language, row.RightToLeft);
    }

    public async Task SetLanguageAsync(string language, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        var rightToLeft = string.Equals(language, "ar", StringComparison.OrdinalIgnoreCase);
        var row = await _db.LanguageSettings.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            _db.LanguageSettings.Add(new LanguageSetting { Id = 1, Language = language, RightToLeft = rightToLeft });
        }
        else
        {
            row.Language = language;
            row.RightToLeft = rightToLeft;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
