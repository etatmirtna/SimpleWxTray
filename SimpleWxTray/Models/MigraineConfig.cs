using System.IO;
using System.Text.Json;

namespace SimpleWxTray.Models;

/// <summary>
/// Configurable thresholds and score weights for the Migraine Index.
/// Defaults match SimpleWx's _loadMigraineConfig() DEFAULTS block exactly.
///
/// Persisted to %APPDATA%\SimpleWxTray\migraine_config.json in snake_case
/// (matching SimpleWx's JSON key format) so a config file can be shared
/// between the desklet and the tray app if desired.
/// </summary>
public class MigraineConfig
{
    // ── Barometric pressure (inHg delta over the observation window) ───────────
    public double PressureDropMild { get; set; } = 0.03;
    public double PressureDropSharp { get; set; } = 0.10;
    public int ScorePressureMild { get; set; } = 2;
    public int ScorePressureSharp { get; set; } = 3;

    // ── Kp geomagnetic index ──────────────────────────────────────────────────
    public double KpThresholdMild { get; set; } = 4;
    public double KpThresholdSevere { get; set; } = 6;
    public int ScoreKpMild { get; set; } = 2;
    public int ScoreKpSevere { get; set; } = 3;

    // ── Particle flux ─────────────────────────────────────────────────────────
    public double ElectronElevated { get; set; } = 100_000;  // e⁻ >2 MeV, pfu
    public double ProtonElevated { get; set; } = 10;        // p⁺ >10 MeV, pfu (NOAA S1 threshold)
    public int ScoreElectron { get; set; } = 2;
    public int ScoreProton { get; set; } = 2;

    // ── Environmental ─────────────────────────────────────────────────────────
    public double TempSwing { get; set; } = 10;   // °F over 24-hr forecast window
    public int ScoreTempSwing { get; set; } = 1;
    public double WindHigh { get; set; } = 20;   // mph
    public int ScoreWind { get; set; } = 1;

    // ── Moon phase (days tolerance around new/full) ───────────────────────────
    public double MoonNewWindow { get; set; } = 1.5;
    public double MoonFullWindow { get; set; } = 1.5;
    public int ScoreMoonNew { get; set; } = 1;
    public int ScoreMoonFull { get; set; } = 1;

    // ── Aurora ────────────────────────────────────────────────────────────────
    public int ScoreAurora { get; set; } = 1;

    // ── Persistence ───────────────────────────────────────────────────────────

    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SimpleWxTray",
        "migraine_config.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower  // matches SimpleWx key format
    };

    /// <summary>
    /// Loads config from disk, falling back to defaults on any error or missing file.
    /// On first run, writes the defaults so the user has a file to edit.
    /// </summary>
    public static MigraineConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize<MigraineConfig>(json, JsonOpts) ?? new();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MigraineConfig] Load failed: {ex.Message}");
        }

        // First run — write defaults so user can discover and edit the file
        var defaults = new MigraineConfig();
        defaults.Save();
        return defaults;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MigraineConfig] Save failed: {ex.Message}");
        }
    }
}
