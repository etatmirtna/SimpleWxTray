// ══════════════════════════════════════════════════════════════
// Models/AppSettings.cs  — NEW FILE
//
// All settings from SimpleWx settings-schema.json, stored as
// JSON at %APPDATA%\SimpleWxTray\settings.json.
//
// Defaults match the schema's "default" values exactly.
// Always 5 favorite slots — empty slots have IsValid=false.
// ══════════════════════════════════════════════════════════════
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimpleWxTray.Models;

public class AppSettings
{
    // ── General ───────────────────────────────────────────────────────────────
    [JsonPropertyName("use_geolocation")]
    public bool UseGeolocation { get; set; } = true;

    /// <summary>"F" or "C" — temperature units.</summary>
    [JsonPropertyName("units")]
    public string Units { get; set; } = "F";

    /// <summary>Weather refresh interval in minutes (10–120).</summary>
    [JsonPropertyName("refresh_interval")]
    public int RefreshInterval { get; set; } = 30;

    /// <summary>1-based index of the default favorite location.</summary>
    [JsonPropertyName("default_favorite")]
    public int DefaultFavorite { get; set; } = 1;

    // ── Section visibility ────────────────────────────────────────────────────
    [JsonPropertyName("show_space_wx")]
    public bool ShowSpaceWx { get; set; } = true;

    [JsonPropertyName("show_band_conditions")]
    public bool ShowBandConds { get; set; } = true;

    [JsonPropertyName("show_7day")]
    public bool Show7Day { get; set; } = true;

    [JsonPropertyName("show_migraine")]
    public bool ShowMigraine { get; set; } = true;

    // ── First-run ─────────────────────────────────────────────────────────────
    [JsonPropertyName("disclaimer_acknowledged")]
    public bool DisclaimerAcknowledged { get; set; } = false;

    // ── Favorite locations (always exactly 5 slots) ───────────────────────────
    [JsonPropertyName("favorites")]
    public List<FavoriteLocation> Favorites { get; set; } = new()
    {
        new() { Name = "Columbus, OH",      Lat = 39.9833, Lon = -82.9833 },
        new() { Name = "Reynoldsburg, OH",  Lat = 39.9548, Lon = -82.8121 },
        new(),
        new(),
        new(),
    };

    // ── Persistence ───────────────────────────────────────────────────────────

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SimpleWxTray", "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
                if (settings != null)
                {
                    // Ensure always exactly 5 slots
                    while (settings.Favorites.Count < 5) settings.Favorites.Add(new());
                    if (settings.Favorites.Count > 5) settings.Favorites = settings.Favorites[..5];
                    return settings;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AppSettings] Load failed: {ex.Message}");
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath)!;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AppSettings] Save failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Returns only the valid (non-empty) favorites in a defensively copied list.
    /// </summary>
    public List<FavoriteLocation> ValidFavorites =>
        Favorites.Where(f => f.IsValid).ToList();

    /// <summary>0-based index of the default favorite, clamped to ValidFavorites range.</summary>
    public int DefaultFavoriteIndex(List<FavoriteLocation> valid) =>
        Math.Clamp(DefaultFavorite - 1, 0, Math.Max(0, valid.Count - 1));
}