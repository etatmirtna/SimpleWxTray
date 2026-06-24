// ══════════════════════════════════════════════════════════════
// Models/ForecastDay.cs  — REPLACE (Phase 3)
// Adds HighDisplay / LowDisplay pre-formatted strings.
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class ForecastDay
{
    public string DayName { get; set; } = "---";
    public string IconUrl { get; set; } = string.Empty;
    public double HighF { get; set; }
    public double LowF { get; set; }
    public bool HasLow { get; set; }

    /// <summary>Pre-formatted high e.g. "86°" or "30°C".</summary>
    public string HighDisplay { get; set; } = "--";

    /// <summary>Pre-formatted low e.g. "61°" or "16°C".</summary>
    public string LowDisplay { get; set; } = "--";

    public string WindArrow { get; set; } = "?";
    public string WindSpeed { get; set; } = "--";
    public string DetailedForecast { get; set; } = string.Empty;
}