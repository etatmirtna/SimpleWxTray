using SimpleWxTray.Helpers;
using SimpleWxTray.Models;
using System.Diagnostics;
using System.Net.Http;
using System.Xml.Linq;

namespace SimpleWxTray.Services;

/// <summary>
/// Phase 2 addition: MUF from HamQSL XML.
///
/// The desklet v11 comment confirms: "Adding support for calling HamQSL API
/// to get MUF data."  The field is <mufde> in the solardata element — the
/// MUF for a mid-latitude path (DE = Deutschland/Europe reference, ~3000 km).
///
/// BandConditionResult now also carries MufMhz, MufDisplay, MufColor.
/// All other logic identical to Phase 1.
/// </summary>
public class BandConditionService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(25)
    };

    private const string HamQslUrl = "https://www.hamqsl.com/solarxml.php";
    private const double QthLatitude = 39.96;

    // ── Public API ─────────────────────────────────────────────────────────────

    public async Task<BandConditionResult> GetBandConditionsAsync(
        double fallbackKp = 0, int fallbackSfi = 0, double fallbackForecastKp = 0)
    {
        try
        {
            var xml = await Http.GetStringAsync(HamQslUrl);
            return ParseHamQSL(xml, fallbackKp, fallbackSfi, fallbackForecastKp);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BandConditionService] HamQSL failed: {ex.Message}");
            return BuildFallback(fallbackKp, fallbackSfi, fallbackForecastKp);
        }
    }

    // ── XML parsing ────────────────────────────────────────────────────────────

    private static BandConditionResult ParseHamQSL(
        string xml, double kp, int sfi, double forecastKp)
    {
        XDocument doc;
        try { doc = XDocument.Parse(xml); }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BandConditionService] XML parse: {ex.Message}");
            return BuildFallback(kp, sfi, forecastKp);
        }

        var sd = doc.Root?.Element("solardata");
        if (sd == null) return BuildFallback(kp, sfi, forecastKp);

        // ── Solar scalar values ──────────────────────────────────────────────
        int sunspots = ParseInt(sd, "sunspots");
        int aIndex = ParseInt(sd, "aindex");
        double bz = ParseDouble(sd, "magneticfield");
        int auroraPct = ParseInt(sd, "aurora");
        double auroraLat = ParseDouble(sd, "latdegree", 90);

        // ── MUF from HamQSL (v11 addition) ──────────────────────────────────
        // Try mufde first (MUF for ~3000 km DE path), then muf as fallback.
        double mufMhz = ParseDouble(sd, "mufde");
        if (mufMhz <= 0) mufMhz = ParseDouble(sd, "muf");

        string mufDisplay, mufColor;
        if (mufMhz > 0)
        {
            int mufRound = (int)Math.Round(mufMhz);
            mufDisplay = $"MUF = {mufRound} MHz";
            // Colour: desklet — green ≥14 MHz (20m open), yellow ≥7 MHz, red <7 MHz
            mufColor = mufRound >= 14 ? "#44cc44" : mufRound >= 7 ? "#cccc00" : "#ff4400";
        }
        else
        {
            mufDisplay = "MUF = No Report";
            mufColor = "#888888";
        }

        // ── Aurora ──────────────────────────────────────────────────────────
        bool auroraVisible = QthLatitude >= auroraLat && auroraLat < 90;
        var auroraDisplay = auroraVisible ? $"Visible! {auroraPct}%" : $"Above {auroraLat:F1}°N";
        var auroraColor = auroraVisible ? "#aa44ff" : "#888888";

        // ── Band conditions ──────────────────────────────────────────────────
        bool isDay = IsDay();
        var timeKey = isDay ? "day" : "night";
        var hfMap = BuildHfMap(sd);
        string Hf(string name) =>
            hfMap.TryGetValue((name, timeKey), out var c) ? Normalise(c) : "--";

        var bands = new List<BandEntry>
        {
            new() { Band = "160/80m",    Condition = Hf("80m-40m") },
            new() { Band = "40m",    Condition = Hf("80m-40m") },
            new() { Band = "30/20m", Condition = CondPair(Hf("30m-20m"), Hf("30m-20m")) },
            new() { Band = "17/15m", Condition = CondPair(Hf("17m-15m"), Hf("17m-15m")) },
            new() { Band = "12/10m", Condition = CondPair(Hf("12m-10m"), Hf("12m-10m")) },
            new() { Band = "6m",     Condition = GetVhfCondition(sd, timeKey) },
            new() { Band = "2m",     Condition = Get2mCondition(sd, timeKey) },
        };

        return new BandConditionResult
        {
            BandConditions = new BandConditions
            {
                Bands = bands,
                ObservationTime = DateTime.UtcNow,
                IsDay = isDay
            },
            Sunspots = sunspots,
            SunspotsColor = SolarCalculator.SunspotsColor(sunspots),
            AIndex = aIndex,
            AIndexColor = SolarCalculator.AIndexColor(aIndex),
            Bz = bz,
            BzFormatted = $"{(bz >= 0 ? "+" : "")}{bz:F1}",
            BzColor = SolarCalculator.BzColor(bz),
            AuroraVisible = auroraVisible,
            AuroraLatDeg = auroraLat,
            AuroraDisplay = auroraDisplay,
            AuroraColor = auroraColor,
            MufMhz = mufMhz,
            MufDisplay = mufDisplay,
            MufColor = mufColor
        };
    }

    // ── HF band map from calculatedconditions element ──────────────────────────

    private static Dictionary<(string, string), string> BuildHfMap(XElement sd)
    {
        var map = new Dictionary<(string, string), string>();
        var condEl = sd.Element("calculatedconditions");
        if (condEl == null) return map;
        foreach (var band in condEl.Elements("band"))
        {
            var name = band.Attribute("name")?.Value;
            var time = band.Attribute("time")?.Value;
            var cond = band.Value?.Trim();
            if (name != null && time != null && cond != null)
                map[(name, time)] = cond;
        }
        return map;
    }

    // ── VHF phenomena ─────────────────────────────────────────────────────────

    private static string GetVhfCondition(XElement sd, string timeKey)
    {
        var vhf = sd.Element("calculatedvhfconditions");
        if (vhf == null) return "Poor";
        var aurora = GetVhfPhenomenon(vhf, "vhf-aurora", "northern_hemi", timeKey);
        var eskip = GetVhfPhenomenon(vhf, "E-Skip", "north_america", timeKey);
        if (!string.IsNullOrEmpty(aurora) && !aurora.Contains("Closed")) return "Aurora";
        if (!string.IsNullOrEmpty(eskip) && !eskip.Contains("Closed")) return "Es";
        return "Poor";
    }

    private static string Get2mCondition(XElement sd, string timeKey)
    {
        var vhf = sd.Element("calculatedvhfconditions");
        var aurora = vhf == null ? null
                   : GetVhfPhenomenon(vhf, "vhf-aurora", "northern_hemi", timeKey);
        return !string.IsNullOrEmpty(aurora) && !aurora.Contains("Closed") ? "Aurora" : "Poor";
    }

    private static string GetVhfPhenomenon(XElement vhf, string name, string loc, string time) =>
        vhf.Elements("phenomenon")
           .FirstOrDefault(e =>
               SE(e.Attribute("name")?.Value, name) &&
               SE(e.Attribute("location")?.Value, loc))
           ?.Value?.Trim() ?? string.Empty;

    // ── Fallback bands (Kp + SFI formulas — port of desklet) ─────────────────

    private static BandConditionResult BuildFallback(double kp, int sfi, double forecastKp)
    {
        var effectiveKp = Math.Max(kp, forecastKp);
        var isDay = IsDay();
        return new BandConditionResult
        {
            BandConditions = new BandConditions
            {
                Bands = new List<BandEntry>
                {
                    new() { Band = "80m",    Condition = Cond80(kp) },
                    new() { Band = "40m",    Condition = Cond40(kp, sfi) },
                    new() { Band = "30/20m", Condition = CondPair(CondMid(kp,sfi,80,100),  CondMid(kp,sfi,90,120)) },
                    new() { Band = "17/15m", Condition = CondPair(CondHigh(kp,sfi,100,130),CondHigh(kp,sfi,110,150)) },
                    new() { Band = "12/10m", Condition = CondPair(CondHigh(kp,sfi,120,150),CondHigh(kp,sfi,130,160)) },
                    new() { Band = "6m",     Condition = CondVhf(kp, sfi, forecastKp) },
                    new() { Band = "2m",     Condition = Cond2m(effectiveKp, sfi) },
                },
                IsDay = isDay,
                ObservationTime = DateTime.UtcNow
            },
            MufDisplay = "MUF = No Report",
            MufColor = "#888888"
        };
    }

    private static string Cond80(double kp) => kp >= 5 ? "Poor" : kp >= 3 ? "Fair" : "Good";
    private static string Cond40(double kp, int sfi) =>
        kp >= 5 ? "Poor" : kp >= 4 ? "Fair" :
        (sfi >= 100 && kp <= 2 ? "Good" : sfi >= 80 ? "Fair" : "Poor");
    private static string CondMid(double kp, int sfi, int f, int g) =>
        kp >= 4 ? "Poor" : sfi >= g ? "Good" : sfi >= f ? "Fair" : "Poor";
    private static string CondHigh(double kp, int sfi, int f, int g) =>
        kp >= 4 ? "Poor" : sfi >= g ? "Good" : sfi >= f ? "Fair" : "Poor";
    private static string CondVhf(double kp, int sfi, double forecastKp)
    {
        if (Math.Max(kp, forecastKp) >= 5) return "Aurora";
        return sfi >= 150 ? "Good" : sfi >= 120 ? "Fair" : "Poor";
    }
    private static string Cond2m(double effectiveKp, int sfi)
    {
        if (effectiveKp >= 5) return "Aurora";
        if (sfi >= 180) return "Es?";
        return "Poor";
    }
    private static string CondPair(string c1, string c2)
    {
        var rank = new Dictionary<string, int>
        { {"Poor",0},{"Fair",1},{"Good",2},{"Aurora",3},{"Es",1},{"Es?",1} };
        return rank.GetValueOrDefault(c1, 0) <= rank.GetValueOrDefault(c2, 0) ? c1 : c2;
    }
    private static string Normalise(string raw) => raw.ToLowerInvariant() switch
    {
        var s when s.Contains("good") || s.Contains("open") || s.Contains("excel") => "Good",
        var s when s.Contains("fair") => "Fair",
        var s when s.Contains("poor") || s.Contains("disturb") => "Poor",
        var s when s.Contains("clos") => "Closed",
        "" => "--",
        _ => raw
    };

    private static bool IsDay()
    {
        var utc = DateTime.UtcNow;
        double h = utc.Hour + utc.Minute / 60.0;
        const double lat = QthLatitude * Math.PI / 180.0;
        int n = utc.DayOfYear;
        double b = 2 * Math.PI * (n - 1) / 365.0;
        double dec = 0.006918 - 0.399912 * Math.Cos(b) + 0.070257 * Math.Sin(b)
                   - 0.006758 * Math.Cos(2 * b) + 0.000907 * Math.Sin(2 * b);
        double cosH = -Math.Tan(lat) * Math.Tan(dec);
        if (cosH < -1) return true; if (cosH > 1) return false;
        double haHours = Math.Acos(cosH) * 12 / Math.PI;
        double eot = (0.000075 + 0.001868 * Math.Cos(b) - 0.032077 * Math.Sin(b)
                    - 0.014615 * Math.Cos(2 * b) - 0.04089 * Math.Sin(2 * b)) * 229.18 / 60.0;
        double noon = 12 - (-83.00 / 15.0) - eot;
        return h >= noon - haHours && h <= noon + haHours;
    }

    private static int ParseInt(XElement sd, string tag, int def = 0) =>
        int.TryParse(sd.Element(tag)?.Value?.Trim(), out var v) ? v : def;
    private static double ParseDouble(XElement sd, string tag, double def = 0) =>
        double.TryParse(sd.Element(tag)?.Value?.Trim(),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : def;
    private static bool SE(string? a, string? b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}