// ══════════════════════════════════════════════════════════════
// Models/WeatherData.cs  — REPLACE (Phase 3)
// Adds TemperatureDisplay, TodayHighDisplay, TodayLowDisplay
// pre-formatted strings for the current units setting.
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class WeatherData
{
    public double TemperatureF { get; set; }
    public double TemperatureC => (TemperatureF - 32) * 5.0 / 9.0;

    /// <summary>Pre-formatted temperature string e.g. "72°F" or "22°C".</summary>
    public string TemperatureDisplay { get; set; } = "--";

    public string Condition { get; set; } = string.Empty;
    public int HumidityPct { get; set; }
    public string WindDescription { get; set; } = string.Empty;
    public double WindSpeedMph { get; set; }
    public string WindDirectionText { get; set; } = string.Empty;
    public string WindArrow { get; set; } = "?";
    public double BarometricPressureInHg { get; set; }
    public double ForecastTempSwingF { get; set; }
    public string StationId { get; set; } = "KCMH";
    public string IconUrl { get; set; } = string.Empty;
    public bool IsDaytime { get; set; } = true;
    public double TodayHighF { get; set; }
    public double TodayLowF { get; set; }
    public bool HasHiLo { get; set; }

    /// <summary>Pre-formatted today high e.g. "86°F" or "30°C".</summary>
    public string TodayHighDisplay { get; set; } = "--";

    /// <summary>Pre-formatted tonight low e.g. "61°F" or "16°C".</summary>
    public string TodayLowDisplay { get; set; } = "--";

    public string SunriseLocal { get; set; } = "--";
    public string SunsetLocal { get; set; } = "--";

    public static WeatherData Placeholder => new()
    {
        TemperatureF = 0,
        TemperatureDisplay = "--°F",
        Condition = "Loading…",
        WindArrow = "?",
        SunriseLocal = "--",
        SunsetLocal = "--",
        TodayHighDisplay = "--",
        TodayLowDisplay = "--"
    };
}