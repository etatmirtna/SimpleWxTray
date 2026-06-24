// ══════════════════════════════════════════════════════════════
// Services/SpaceWeatherService.cs  — REPLACE (Phase 3)
//
// Endpoint corrections from config.json:
//   SFI  → products/summary/10cm-flux.json         (was solar-cycle archive)
//   X-ray → json/goes/primary/xray-flares-latest.json (was xrays-1-day)
//   Kp   → json/planetary_k_index_1m.json  KEPT    (desklet's endpoint is buggy
//           for array-of-arrays; ours returns proper objects with estimated_kp)
// ══════════════════════════════════════════════════════════════
using SimpleWxTray.Helpers;
using SimpleWxTray.Models;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimpleWxTray.Services;

public class SpaceWeatherService
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("https://services.swpc.noaa.gov/"),
        Timeout = TimeSpan.FromSeconds(20)
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public async Task<SpaceWeatherData> GetSpaceWeatherAsync()
    {
        var kpTask = SafeFetch(FetchKpAndForecastAsync, (Kp: 0.0, ForecastKp: 0.0));
        var xrayTask = SafeFetch(FetchXRayAsync, "--");
        var fluxTask = SafeFetch(FetchSolarFluxAsync, 0);
        var windTask = SafeFetch(FetchSolarWindAsync, 0.0);
        var electronTask = SafeFetch(FetchElectronFluxAsync, (Flux: 0.0, Display: "--"));
        var protonTask = SafeFetch(FetchProtonFluxAsync, (Flux: 0.0, Display: "--"));

        await Task.WhenAll(kpTask, xrayTask, fluxTask, windTask, electronTask, protonTask);

        var kpData = kpTask.Result;
        var xray = xrayTask.Result;
        var flux = fluxTask.Result;
        var wind = windTask.Result;
        var electron = electronTask.Result;
        var proton = protonTask.Result;
        var kp = kpData.Kp;
        var (kpLabel, kpColor) = SolarCalculator.KpState(kp);

        return new SpaceWeatherData
        {
            KpIndex = kp,
            KpStateLabel = kpLabel,
            KpColor = kpColor,
            XRayClass = xray,
            XRayColor = SolarCalculator.XRayColor(xray),
            SolarFlux = flux,
            SfiColor = SolarCalculator.SfiColor(flux),
            SolarWindSpeed = wind > 0 ? $"{wind:F0} km/s" : "--",
            SolarWindColor = SolarCalculator.SolarWindColor(wind),
            ElectronFlux = electron.Flux,
            ElectronDisplay = electron.Display,
            ElectronColor = SolarCalculator.ElectronColor(electron.Flux, 100_000),
            ProtonFlux = proton.Flux,
            ProtonDisplay = proton.Display,
            ProtonColor = SolarCalculator.ProtonColor(proton.Flux),
            GeomagneticStorm = KpToStormLevel(kp),
            ForecastKp = kpData.ForecastKp,
            ObservationTime = DateTime.UtcNow
        };
    }

    // ── Fetchers ───────────────────────────────────────────────────────────────

    private async Task<(double Kp, double ForecastKp)> FetchKpAndForecastAsync()
    {
        var kpTask = FetchObservedKpAsync();
        var forecastTask = FetchForecastKpAsync();
        await Task.WhenAll(kpTask, forecastTask);
        return (await kpTask, await forecastTask);
    }

    private async Task<double> FetchObservedKpAsync()
    {
        // Kept: json/planetary_k_index_1m.json returns proper objects.
        // config.json uses products/noaa-planetary-k-index.json whose array-of-arrays
        // format causes the desklet's .Kp property access to return undefined.
        var entries = await Http.GetFromJsonAsync<List<KpEntry>>(
            "json/planetary_k_index_1m.json", JsonOpts);
        return entries?.LastOrDefault(e => e.EstimatedKp.HasValue)?.EstimatedKp ?? 0.0;
    }

    private async Task<double> FetchForecastKpAsync()
    {
        // config.json: products/noaa-planetary-k-index-forecast.json (confirmed)
        // Returns array-of-arrays: first row = headers, data rows follow.
        using var doc = await Http.GetFromJsonAsync<JsonDocument>(
            "products/noaa-planetary-k-index-forecast.json", JsonOpts);
        if (doc is null) return 0;
        var rows = doc.RootElement;
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() < 2) return 0;
        var now = DateTime.UtcNow;
        double? future = null, lastSeen = null;
        bool header = true;
        foreach (var row in rows.EnumerateArray())
        {
            if (header) { header = false; continue; }
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 2) continue;
            var kpStr = row[1].GetString() ?? "";
            if (!double.TryParse(kpStr, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out double rowKp)) continue;
            lastSeen = rowKp;
            if (!future.HasValue &&
                DateTime.TryParse(row[0].GetString() ?? "", out var t) &&
                t.ToUniversalTime() > now)
                future = rowKp;
        }
        return future ?? lastSeen ?? 0;
    }

    /// <summary>
    /// config.json: products/summary/10cm-flux.json
    /// Returns {"time_stamp":"...", "flux":185.1}  — much simpler than the solar-cycle archive.
    /// </summary>
    private async Task<int> FetchSolarFluxAsync()
    {
        // Handles both array (legacy) and object (current) response shapes
        using var doc = await Http.GetFromJsonAsync<JsonDocument>(
            "products/summary/10cm-flux.json", JsonOpts);
        if (doc is null) return 0;
        var root = doc.RootElement;
        JsonElement entry = root.ValueKind == JsonValueKind.Array
            ? root[root.GetArrayLength() - 1]
            : root;
        if (entry.TryGetProperty("flux", out var fluxProp))
            return (int)Math.Round(fluxProp.GetDouble());
        return 0;
    }

    /// <summary>
    /// config.json: json/goes/primary/xray-flares-latest.json
    /// Returns latest flare events; each entry has current_class ("B3.1", "M1.2", etc.)
    /// Falls back to "--" when no flares reported.
    /// </summary>
    private async Task<string> FetchXRayAsync()
    {
        var entries = await Http.GetFromJsonAsync<List<XRayFlareEntry>>(
            "json/goes/primary/xray-flares-latest.json", JsonOpts);
        // latest entry, prefer non-null current_class
        var latest = entries?.LastOrDefault(e => !string.IsNullOrEmpty(e.CurrentClass));
        return latest?.CurrentClass ?? "--";
    }

    private async Task<double> FetchSolarWindAsync()
    {
        var rows = await Http.GetFromJsonAsync<List<string[]>>(
            "products/solar-wind/plasma-7-day.json", JsonOpts);
        if (rows == null || rows.Count < 2) return 0;
        for (int i = rows.Count - 1; i >= 1; i--)
        {
            var row = rows[i];
            if (row.Length > 2 && double.TryParse(row[2], out var s) && s > 0) return s;
        }
        return 0;
    }

    private async Task<(double Flux, string Display)> FetchElectronFluxAsync()
    {
        var entries = await Http.GetFromJsonAsync<List<ParticleEntry>>(
            "json/goes/primary/differential-electrons-1-day.json", JsonOpts);
        if (entries == null || entries.Count == 0) return (0, "--");
        var latestTime = entries.Last().TimeTag;
        var channel = entries
            .Where(e => e.TimeTag == latestTime && e.Energy?.Contains("79") == true && e.Flux.HasValue)
            .LastOrDefault();
        if (channel?.Flux is not double flux) return (0, "--");
        return (flux, flux >= 1000 ? $"{flux / 1000:F1}k" : $"{(int)Math.Round(flux)}");
    }

    private async Task<(double Flux, string Display)> FetchProtonFluxAsync()
    {
        var entries = await Http.GetFromJsonAsync<List<ParticleEntry>>(
            "json/goes/primary/integral-protons-1-day.json", JsonOpts);
        if (entries == null || entries.Count == 0) return (0, "--");
        var latestTime = entries.Last().TimeTag;
        var channel = entries
            .Where(e => e.TimeTag == latestTime && e.Energy?.Contains("10 MeV") == true && e.Flux.HasValue)
            .LastOrDefault();
        if (channel?.Flux is not double flux) return (0, "--");
        return (flux, $"{flux:F2}");
    }

    private static string KpToStormLevel(double kp) => kp switch
    {
        >= 9 => "G5",
        >= 8 => "G4",
        >= 7 => "G3",
        >= 6 => "G2",
        >= 5 => "G1",
        _ => "None"
    };

    private static async Task<T> SafeFetch<T>(Func<Task<T>> fetch, T fallback)
    {
        try { return await fetch(); }
        catch (Exception ex) { Debug.WriteLine($"[SpaceWx] {ex.Message}"); return fallback; }
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────
    private record KpEntry(
        [property: JsonPropertyName("time_tag")] string? TimeTag,
        [property: JsonPropertyName("estimated_kp")] double? EstimatedKp);

    private record XRayFlareEntry(
        [property: JsonPropertyName("time_tag")] string? TimeTag,
        [property: JsonPropertyName("current_class")] string? CurrentClass);

    private record ParticleEntry(
        [property: JsonPropertyName("time_tag")] string? TimeTag,
        [property: JsonPropertyName("energy")] string? Energy,
        [property: JsonPropertyName("flux")] double? Flux);
}