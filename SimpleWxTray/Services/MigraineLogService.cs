// ══════════════════════════════════════════════════════════════
// Services/MigraineLogService.cs  — NEW FILE
//
// Port of SimpleWx desklet _ensureCsvExists() + _logMigraineScore().
//
// CSV is written to %APPDATA%\SimpleWxTray\migraine_log.csv only
// when the migraine score CHANGES (same guard as the desklet's
//   if (score !== this._lastLoggedScore) { ... })
//
// Column order and names are identical to the desklet so any
// analysis spreadsheets or scripts work against both.
// ══════════════════════════════════════════════════════════════
using System.Diagnostics;
using System.IO;
using System.Text;

namespace SimpleWxTray.Services;

public class MigraineLogService
{
    // ── CSV path ───────────────────────────────────────────────────────────────

    private static readonly string LogDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                     "SimpleWxTray");

    private static readonly string LogPath = Path.Combine(LogDir, "migraine_log.csv");

    // ── CSV column header — exactly matches desklet ─────────────────────────────
    private static readonly string CsvHeader = string.Join(",",
        "timestamp", "location", "migraine_score", "migraine_level",
        "kp_index", "forecast_kp", "sfi", "xray_class",
        "electron_flux", "proton_flux", "solar_wind_kmps",
        "pressure_inHg", "pressure_trend",
        "temp_swing_F", "wind_speed_mph",
        "moon_phase", "moon_age_days", "moon_illum_pct",
        "aurora_visible"
    );

    private int _lastLoggedScore = -1;

    // ── Public API ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Writes a CSV row if and only if <paramref name="score"/> differs from
    /// the last logged value.  All values passed in match the desklet's column
    /// order.  Call this from DataRefreshService after RecalcMigraineIndex().
    /// </summary>
    public void LogIfChanged(
        int score, string level,
        double kp, double forecastKp,
        int sfi, string xrayClass,
        double electronFlux, double protonFlux,
        string solarWindSpeed,
        double pressureInHg, string pressureTrend,
        double tempSwingF, double windSpeedMph,
        string moonPhase, double moonAgeDays, int moonIllumPct,
        bool auroraVisible,
        string location = "Columbus, OH")
    {
        if (score == _lastLoggedScore) return;
        _lastLoggedScore = score;

        try
        {
            EnsureCsvExists();

            // Parse km/s from "425 km/s" or similar
            double solarWindKmps = 0;
            var numMatch = System.Text.RegularExpressions.Regex.Match(solarWindSpeed, @"\d+");
            if (numMatch.Success) double.TryParse(numMatch.Value, out solarWindKmps);

            var ts = DateTime.Now.ToString("o");   // ISO 8601 with timezone
            var row = string.Join(",",
                $"\"{ts}\"",
                $"\"{EscapeCsv(location)}\"",
                score,
                $"\"{level}\"",
                kp.ToString("F1"),
                forecastKp.ToString("F1"),
                sfi,
                $"\"{EscapeCsv(xrayClass)}\"",
                (long)electronFlux,
                protonFlux.ToString("F3"),
                solarWindKmps,
                pressureInHg > 0 ? pressureInHg.ToString("F2") : "",
                $"\"{pressureTrend}\"",
                tempSwingF.ToString("F1"),
                windSpeedMph.ToString("F1"),
                $"\"{EscapeCsv(moonPhase)}\"",
                moonAgeDays.ToString("F2"),
                moonIllumPct,
                auroraVisible ? "1" : "0"
            );

            File.AppendAllText(LogPath, row + Environment.NewLine, Encoding.UTF8);
            Debug.WriteLine($"[MigraineLog] Score={score} ({level}) → logged");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MigraineLog] Write failed: {ex.Message}");
        }
    }

    /// <summary>Returns the full path to the CSV log file.</summary>
    public string LogFilePath => LogPath;

    // ── Private helpers ────────────────────────────────────────────────────────

    private static void EnsureCsvExists()
    {
        if (!Directory.Exists(LogDir))
            Directory.CreateDirectory(LogDir);

        if (!File.Exists(LogPath))
            File.WriteAllText(LogPath, CsvHeader + Environment.NewLine, Encoding.UTF8);
    }

    private static string EscapeCsv(string s) => s.Replace("\"", "\"\"");
}