// ══════════════════════════════════════════════════════════════
// Services/WeatherService.cs  — REPLACE (Phase 3)
//
// Phase 3 changes:
//   • lat/lon are parameters, not hardcoded constants
//     — cached per-location; cache invalidates on location change
//   • units parameter → WeatherData.TemperatureDisplay string
//   • GetDailyForecastDaysAsync() takes units for HighDisplay/LowDisplay
// ══════════════════════════════════════════════════════════════
using SimpleWxTray.Helpers;
using SimpleWxTray.Models;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimpleWxTray.Services;

public class WeatherService
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("https://api.weather.gov/"),
        Timeout = TimeSpan.FromSeconds(20),
        DefaultRequestHeaders =
        {
            { "User-Agent", "(SimpleWxTray, WD8TA/Columbus-OH)" },
            { "Accept",     "application/geo+json" }
        }
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // ── Location cache ─────────────────────────────────────────────────────────
    private double _cachedLat = double.NaN;
    private double _cachedLon = double.NaN;
    private string? _stationId;
    private string? _observationsBase;
    private string? _forecastHourlyUrl;
    private string? _forecastDailyUrl;

    private void InvalidateCacheIfLocationChanged(double lat, double lon)
    {
        if (Math.Abs(lat - _cachedLat) > 0.0001 || Math.Abs(lon - _cachedLon) > 0.0001)
        {
            _stationId = null; _observationsBase = null;
            _forecastHourlyUrl = null; _forecastDailyUrl = null;
            _cachedLat = lat; _cachedLon = lon;
        }
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    public async Task<WeatherData> GetWeatherAsync(double lat, double lon, string units = "F")
    {
        InvalidateCacheIfLocationChanged(lat, lon);
        try { return await FetchWeatherAsync(lat, lon, units); }
        catch (HttpRequestException) when (_observationsBase is not null)
        {
            _stationId = null; _observationsBase = null;
            _forecastHourlyUrl = null; _forecastDailyUrl = null;
            return await FetchWeatherAsync(lat, lon, units);
        }
    }

    public async Task<List<ForecastDay>> GetDailyForecastDaysAsync(
        double lat, double lon, string units = "F")
    {
        InvalidateCacheIfLocationChanged(lat, lon);
        if (_forecastDailyUrl is null)
        {
            try { await ResolveStationAsync(lat, lon); }
            catch { return new(); }
        }
        return await SafeFetchForecastDaysAsync(units);
    }

    // ── Private: fetch chain ──────────────────────────────────────────────────

    private async Task<WeatherData> FetchWeatherAsync(double lat, double lon, string units)
    {
        if (_observationsBase is null) await ResolveStationAsync(lat, lon);

        var obsTask = SafeFetchObservationAsync();
        var hourlyTask = SafeFetchHourlyFirstPeriodAsync();
        var dailyTask = SafeFetchDailyHiLoAsync(units);
        await Task.WhenAll(obsTask, hourlyTask, dailyTask);

        var data = await obsTask;
        var hourly = await hourlyTask;
        var daily = await dailyTask;

        data.IconUrl = hourly.IconUrl;
        data.IsDaytime = hourly.IsDaytime;
        data.TodayHighF = daily.HighF;
        data.TodayLowF = daily.LowF;
        data.HasHiLo = daily.HasData;
        data.TodayHighDisplay = daily.HighDisplay;
        data.TodayLowDisplay = daily.LowDisplay;
        data.ForecastTempSwingF = daily.HasData ? Math.Abs(daily.HighF - daily.LowF) : 0;
        data.TemperatureDisplay = FormatTemp(data.TemperatureF, units);

        var (sunrise, sunset) = SolarCalculator.CalcSunriseSunset(lat, lon);
        data.SunriseLocal = sunrise;
        data.SunsetLocal = sunset;
        return data;
    }

    private async Task<WeatherData> SafeFetchObservationAsync()
    {
        try
        {
            var url = $"{_observationsBase}/latest?require_qc=false";
            var resp = await Http.GetFromJsonAsync<ObservationResponse>(url, JsonOpts)
                       ?? throw new InvalidOperationException("NWS null observation.");
            return MapToWeatherData(resp.Properties);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WeatherService] Obs: {ex.Message}");
            return WeatherData.Placeholder;
        }
    }

    private record HourlyFirstPeriod(string IconUrl, bool IsDaytime);
    private async Task<HourlyFirstPeriod> SafeFetchHourlyFirstPeriodAsync()
    {
        if (_forecastHourlyUrl is null) return new("", true);
        try
        {
            var resp = await Http.GetFromJsonAsync<ForecastResponse>(_forecastHourlyUrl, JsonOpts);
            var p0 = resp?.Properties?.Periods?.FirstOrDefault();
            return new(p0?.Icon ?? "", p0?.IsDaytime ?? true);
        }
        catch { return new("", true); }
    }

    private record DailyHiLo(double HighF, double LowF, string HighDisplay, string LowDisplay, bool HasData);
    private async Task<DailyHiLo> SafeFetchDailyHiLoAsync(string units)
    {
        if (_forecastDailyUrl is null) return new(0, 0, "--", "--", false);
        try
        {
            var resp = await Http.GetFromJsonAsync<ForecastResponse>(_forecastDailyUrl, JsonOpts);
            var periods = resp?.Properties?.Periods;
            if (periods is null || periods.Count == 0) return new(0, 0, "--", "--", false);
            var day = periods.FirstOrDefault(p => p.IsDaytime);
            var night = periods.FirstOrDefault(p => !p.IsDaytime);
            if (day is null) return new(0, 0, "--", "--", false);
            double hi = day.Temperature, lo = night?.Temperature ?? hi;
            return new(hi, lo, FormatTemp(hi, units), FormatTemp(lo, units), true);
        }
        catch { return new(0, 0, "--", "--", false); }
    }

    private async Task<List<ForecastDay>> SafeFetchForecastDaysAsync(string units)
    {
        if (_forecastDailyUrl is null) return new();
        try
        {
            var resp = await Http.GetFromJsonAsync<ForecastResponse>(_forecastDailyUrl, JsonOpts);
            var periods = resp?.Properties?.Periods;
            if (periods is null) return new();
            var days = new List<ForecastDay>();
            for (int i = 0; i < periods.Count && days.Count < 7; i++)
            {
                var p = periods[i];
                if (!p.IsDaytime) continue;
                var night = (i + 1 < periods.Count && !periods[i + 1].IsDaytime) ? periods[i + 1] : null;
                days.Add(new ForecastDay
                {
                    DayName = NormalizeDayName(p.Name ?? "---"),
                    IconUrl = p.Icon ?? string.Empty,
                    HighF = p.Temperature,
                    LowF = night?.Temperature ?? p.Temperature,
                    HasLow = night is not null,
                    HighDisplay = FormatTemp(p.Temperature, units),
                    LowDisplay = night is not null ? FormatTemp(night.Temperature, units) : "--",
                    WindArrow = SolarCalculator.WindArrow(p.WindDirection ?? ""),
                    WindSpeed = p.WindSpeed ?? "--",
                    DetailedForecast = !string.IsNullOrEmpty(p.DetailedForecast)
                        ? p.DetailedForecast
                        : $"{NormalizeDayName(p.Name ?? "---")}: {p.ShortForecast}"
                });
            }
            return days;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WeatherService] ForecastDays: {ex.Message}");
            return new();
        }
    }

    private async Task ResolveStationAsync(double lat, double lon)
    {
        var pointsResp = await Http.GetFromJsonAsync<PointsResponse>(
            $"points/{lat:F4},{lon:F4}", JsonOpts)
            ?? throw new InvalidOperationException("NWS points null.");
        var props = pointsResp.Properties;
        _forecastHourlyUrl = props.ForecastHourly;
        _forecastDailyUrl = props.Forecast;
        var stationsResp = await Http.GetFromJsonAsync<StationsResponse>(
            props.ObservationStations, JsonOpts)
            ?? throw new InvalidOperationException("NWS stations null.");
        if (stationsResp.Features.Count == 0) throw new InvalidOperationException("No stations.");
        _stationId = stationsResp.Features[0].Properties.StationIdentifier;
        _observationsBase = $"https://api.weather.gov/stations/{_stationId}/observations";
        _cachedLat = lat; _cachedLon = lon;
        System.Diagnostics.Debug.WriteLine($"[WeatherService] Station: {_stationId}");
    }

    private WeatherData MapToWeatherData(ObservationProperties p)
    {
        var tempF = p.Temperature?.Value is double tc ? CToF(tc) : 0.0;
        var windMph = KmhToMph(p.WindSpeed?.Value ?? 0);
        var windDir = DegreesToCompass(p.WindDirection?.Value ?? 0);
        var pressure = p.SeaLevelPressure?.Value ?? p.BarometricPressure?.Value ?? 0.0;
        return new WeatherData
        {
            TemperatureF = Math.Round(tempF, 1),
            Condition = p.TextDescription ?? "Unknown",
            HumidityPct = Math.Clamp((int)Math.Round(p.RelativeHumidity?.Value ?? 0), 0, 100),
            WindDescription = windMph < 1 ? "Calm" : $"{windMph:F0} mph {windDir}",
            WindSpeedMph = Math.Round(windMph, 1),
            WindDirectionText = windDir,
            WindArrow = SolarCalculator.WindArrow(windMph < 1 ? "CALM" : windDir),
            BarometricPressureInHg = Math.Round(PaToInHg(pressure), 2),
            StationId = _stationId ?? "KCMH"
        };
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    public static string FormatTemp(double f, string units) =>
        units == "C" ? $"{(f - 32) * 5.0 / 9.0:F0}°C" : $"{f:F0}°F";

    private static string NormalizeDayName(string name)
    {
        string[] specials = ["Today", "This Morning", "This Afternoon", "Tonight", "Overnight"];
        if (specials.Any(s => name.StartsWith(s, StringComparison.OrdinalIgnoreCase)))
            return DateTime.Now.ToString("ddd");
        return name.Length >= 3 ? name[..3] : name;
    }

    private static double CToF(double c) => c * 9.0 / 5.0 + 32.0;
    private static double KmhToMph(double k) => k * 0.621371;
    private static double PaToInHg(double pa) => pa * 0.0002952998751;
    private static string DegreesToCompass(double deg)
    {
        string[] pts = ["N","NNE","NE","ENE","E","ESE","SE","SSE",
                        "S","SSW","SW","WSW","W","WNW","NW","NNW"];
        return pts[(int)Math.Round(((deg % 360) + 360) % 360 / 22.5) % 16];
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────
    private record PointsResponse(PointsProperties Properties);
    private record PointsProperties(
        [property: JsonPropertyName("observationStations")] string ObservationStations,
        [property: JsonPropertyName("forecastHourly")] string? ForecastHourly,
        [property: JsonPropertyName("forecast")] string? Forecast);
    private record StationsResponse([property: JsonPropertyName("features")] List<StationFeature> Features);
    private record StationFeature([property: JsonPropertyName("properties")] StationProperties Properties);
    private record StationProperties([property: JsonPropertyName("stationIdentifier")] string StationIdentifier);
    private record ObservationResponse([property: JsonPropertyName("properties")] ObservationProperties Properties);
    private record ObservationProperties(
        [property: JsonPropertyName("textDescription")] string? TextDescription,
        [property: JsonPropertyName("temperature")] NwsValue? Temperature,
        [property: JsonPropertyName("relativeHumidity")] NwsValue? RelativeHumidity,
        [property: JsonPropertyName("windSpeed")] NwsValue? WindSpeed,
        [property: JsonPropertyName("windDirection")] NwsValue? WindDirection,
        [property: JsonPropertyName("barometricPressure")] NwsValue? BarometricPressure,
        [property: JsonPropertyName("seaLevelPressure")] NwsValue? SeaLevelPressure);
    private record NwsValue(
        [property: JsonPropertyName("value")] double? Value,
        [property: JsonPropertyName("unitCode")] string? UnitCode);
    private record ForecastResponse([property: JsonPropertyName("properties")] ForecastProperties? Properties);
    private record ForecastProperties([property: JsonPropertyName("periods")] List<ForecastPeriod>? Periods);
    private record ForecastPeriod(
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("temperatureUnit")] string? TemperatureUnit,
        [property: JsonPropertyName("isDaytime")] bool IsDaytime,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("icon")] string? Icon,
        [property: JsonPropertyName("windSpeed")] string? WindSpeed,
        [property: JsonPropertyName("windDirection")] string? WindDirection,
        [property: JsonPropertyName("shortForecast")] string? ShortForecast,
        [property: JsonPropertyName("detailedForecast")] string? DetailedForecast);
}