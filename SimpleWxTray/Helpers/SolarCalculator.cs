// ══════════════════════════════════════════════════════════════
// Helpers/SolarCalculator.cs  — NEW FILE
//
// Direct C# ports of SimpleWx desklet calculations:
//   _calcSunriseSunset()  →  CalcSunriseSunset()
//   _calcMoonPhase()      →  CalcMoonPhase()
//   windArrow()           →  WindArrow()
//   kpState()             →  KpState()
//   + colour helpers for SFI, X-ray, solar wind, particles, A-index, Bz
// ══════════════════════════════════════════════════════════════
using SimpleWxTray.Models;

namespace SimpleWxTray.Helpers;

public static class SolarCalculator
{
    private const double D2R = Math.PI / 180.0;
    private static readonly DateTime UnixEpoch =
        new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // ── Sunrise / Sunset ─────────────────────────────────────────────────────
    // Port of SimpleWx _calcSunriseSunset() — NOAA simplified solar algorithm.
    // Returns local time strings, e.g. ("6:15 AM", "8:42 PM").

    public static (string Sunrise, string Sunset) CalcSunriseSunset(double lat, double lon)
    {
        var now = DateTime.Now;

        // Julian Date at midnight UTC for today
        double daysSinceEpoch = Math.Floor((now.ToUniversalTime() - UnixEpoch).TotalDays);
        double jd = daysSinceEpoch + 2440587.5;
        double n = jd - 2451545.0;

        double L = (280.460 + 0.9856474 * n) % 360.0;
        double g = (357.528 + 0.9856003 * n) % 360.0 * D2R;
        double lambda = (L + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * D2R;
        double eps = (23.439 - 0.0000004 * n) * D2R;
        double sinDec = Math.Sin(eps) * Math.Sin(lambda);
        double dec = Math.Asin(sinDec);

        double cosHA = (Math.Sin(-0.833 * D2R) - Math.Sin(lat * D2R) * sinDec)
                     / (Math.Cos(lat * D2R) * Math.Cos(dec));

        if (cosHA < -1) return ("Polar Day", "Polar Day");
        if (cosHA > 1) return ("Polar Night", "Polar Night");

        double HA = Math.Acos(cosHA) / D2R;
        double noon = 12.0 - (lon / 15.0) - ((n % 1.0) * 24.0 - 12.0);
        double rise = noon - HA / 15.0;
        double set = noon + HA / 15.0;

        double tz = TimeZoneInfo.Local.GetUtcOffset(now).TotalHours;
        rise += tz;
        set += tz;

        return (DecimalToTime(((rise % 24) + 24) % 24),
                DecimalToTime(((set % 24) + 24) % 24));
    }

    // ── Moon Phase ────────────────────────────────────────────────────────────
    // Port of SimpleWx _calcMoonPhase() — Jean Meeus "Astronomical Algorithms".
    // Reference new moon: Jan 6, 2000 18:14 UTC = JD 2451550.1

    public static MoonPhaseData CalcMoonPhase()
    {
        double jd = (DateTime.UtcNow - UnixEpoch).TotalDays + 2440587.5;
        double daysSinceNew = (jd - 2451550.1) % 29.53059;
        if (daysSinceNew < 0) daysSinceNew += 29.53059;

        double phase = daysSinceNew / 29.53059 * 2 * Math.PI;
        double illum = (1 - Math.Cos(phase)) / 2;

        return new MoonPhaseData
        {
            AgeDays = daysSinceNew,
            Illumination = illum,
            IllumPct = (int)Math.Round(illum * 100),
            PhaseName = MoonPhaseName(daysSinceNew),
            PhaseEmoji = MoonEmoji(daysSinceNew)
        };
    }

    private static string MoonPhaseName(double age) => age switch
    {
        < 1.85 => "New Moon",
        < 7.38 => "Waxing Crescent",
        < 9.22 => "First Quarter",
        < 14.77 => "Waxing Gibbous",
        < 16.61 => "Full Moon",
        < 22.15 => "Waning Gibbous",
        < 23.99 => "Last Quarter",
        _ => "Waning Crescent"
    };

    private static string MoonEmoji(double age)
    {
        int i = (int)Math.Round(age / 29.53059 * 8) % 8;
        return new[] { "🌑", "🌒", "🌓", "🌔", "🌕", "🌖", "🌗", "🌘" }[i];
    }

    // ── Wind Arrow ────────────────────────────────────────────────────────────
    // Port of SimpleWx windArrow() — returns the Unicode arrow that shows
    // the direction the wind is blowing TOWARD (not from).

    public static string WindArrow(string direction) =>
        direction.Trim().ToUpperInvariant() switch
        {
            "N" => "↓",
            "NNE" => "↓",
            "NE" => "↙",
            "ENE" => "←",
            "E" => "←",
            "ESE" => "←",
            "SE" => "↖",
            "SSE" => "↑",
            "S" => "↑",
            "SSW" => "↑",
            "SW" => "↗",
            "WSW" => "→",
            "W" => "→",
            "WNW" => "→",
            "NW" => "↘",
            "NNW" => "↓",
            "CALM" => "○",
            "VAR" => "~",
            _ => "?"
        };

    // ── Kp State ──────────────────────────────────────────────────────────────
    // Port of SimpleWx kpState() — maps integer Kp (0–9) to label + colour.

    public static (string Label, string Color) KpState(double kp)
    {
        (string label, string color)[] states =
        [
            ("Quiet",          "#44cc44"),
            ("Quiet",          "#44cc44"),
            ("Quiet",          "#88cc44"),
            ("Unsettled",      "#cccc00"),
            ("Active",         "#ffaa00"),
            ("Minor Storm",    "#ff7700"),
            ("Moderate Storm", "#ff4400"),
            ("Strong Storm",   "#ff2200"),
            ("Severe Storm",   "#ff0000"),
            ("Extreme Storm",  "#cc0000"),
        ];
        return states[Math.Clamp((int)Math.Round(kp), 0, 9)];
    }

    // ── Display colour helpers ────────────────────────────────────────────────
    // Each matches SimpleWx's inline colour logic exactly.

    public static string XRayColor(string xrayClass) =>
        string.IsNullOrEmpty(xrayClass) ? "#CCCCCC" :
        xrayClass[0] switch
        {
            'X' => "#ff2200",
            'M' => "#ff8800",
            'C' => "#cccc00",
            _ => "#44cc44"     // A / B / unknown
        };

    /// <param name="sfi">F10.7 solar flux index</param>
    public static string SfiColor(int sfi) =>
        sfi < 100 ? "#44cc44" :
        sfi < 150 ? "#cccc00" :
        sfi < 200 ? "#ff8800" : "#ff4400";

    /// <param name="speedKmh">Solar wind speed in km/s</param>
    public static string SolarWindColor(double speedKmh) =>
        speedKmh < 400 ? "#44cc44" :
        speedKmh < 600 ? "#cccc00" :
        speedKmh < 800 ? "#ff8800" : "#ff2200";

    public static string ElectronColor(double flux, double threshold) =>
        flux < threshold ? "#44cc44" :
        flux < threshold * 10 ? "#cccc00" : "#ff4400";

    public static string ProtonColor(double flux) =>
        flux < 1 ? "#44cc44" :
        flux < 10 ? "#cccc00" :
        flux < 100 ? "#ff8800" : "#ff2200";

    /// <param name="sunspots">Sunspot number from HamQSL</param>
    public static string SunspotsColor(int sunspots) =>
        sunspots >= 100 ? "#44cc44" :
        sunspots >= 50 ? "#cccc00" : "#ff8800";

    /// <param name="aIndex">Geomagnetic A-index from HamQSL</param>
    public static string AIndexColor(int aIndex) =>
        aIndex < 10 ? "#44cc44" :
        aIndex < 30 ? "#cccc00" :
        aIndex < 50 ? "#ff8800" : "#ff2200";

    /// <param name="bz">IMF Bz component in nT (positive = northward)</param>
    public static string BzColor(double bz) =>
        bz >= 0 ? "#44cc44" :
        bz >= -5 ? "#cccc00" :
        bz >= -10 ? "#ff8800" : "#ff2200";

    // ── Private helpers ───────────────────────────────────────────────────────

    private static string DecimalToTime(double d)
    {
        int h = (int)d;
        int m = (int)Math.Round((d - h) * 60);
        if (m == 60) { h++; m = 0; }
        string ampm = h >= 12 ? "PM" : "AM";
        h = h % 12; if (h == 0) h = 12;
        return $"{h}:{m:D2} {ampm}";
    }
}