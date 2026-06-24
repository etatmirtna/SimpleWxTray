// ══════════════════════════════════════════════════════════════
// Services/DataRefreshService.cs  — REPLACE (Phase 3)
// Full: geolocation, location cycling, settings, units, CSV log.
// ══════════════════════════════════════════════════════════════
using SimpleWxTray.Helpers;
using SimpleWxTray.Models;
using SimpleWxTray.ViewModels;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows.Media.Imaging;

namespace SimpleWxTray.Services;

public class DataRefreshService
{
    private readonly TrayPopupViewModel _vm;
    private  AppSettings _settings;
    private readonly WeatherService _weatherSvc;
    private readonly SpaceWeatherService _swpcSvc;
    private readonly BandConditionService _bandSvc;
    private readonly MigraineConfig _mxCfg;
    private readonly MigraineLogService _log;
    private readonly GeolocationService _geoSvc;

    private CancellationTokenSource? _cts;

    private TimeSpan WeatherInterval => TimeSpan.FromMinutes(Math.Max(10, _settings.RefreshInterval));
    private static readonly TimeSpan SpaceWeatherInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan BandInterval = TimeSpan.FromMinutes(30);

    private readonly Queue<double> _pressureHistory = new();
    private const int MaxPressureHistory = 6;
    //private static readonly HttpClient IconHttp = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly HttpClient IconHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
        DefaultRequestHeaders = { { "User-Agent", "(SimpleWxTray, WD8TA/Columbus-OH)" } }
    };

    // ── Location state ────────────────────────────────────────────────────────
    private List<FavoriteLocation> _locations = new();
    private int _locationIndex;
    private FavoriteLocation? _currentLocation;

    public FavoriteLocation? CurrentLocation => _currentLocation;

    public DataRefreshService(TrayPopupViewModel vm, AppSettings settings)
    {
        _vm = vm;
        _settings = settings;
        _weatherSvc = new WeatherService();
        _swpcSvc = new SpaceWeatherService();
        _bandSvc = new BandConditionService();
        _mxCfg = MigraineConfig.Load();
        _log = new MigraineLogService();
        _geoSvc = new GeolocationService();

        _vm.LocationCycleRequested += CycleLocation;
    }

    // ── Lifecycle ──────────────────────────────────────────────────────────────

    public async void Start()
    {
        _cts = new CancellationTokenSource();
        await InitializeLocationAsync();
        _ = RunLoopAsync(WeatherInterval, FetchWeatherAsync, _cts.Token);
        _ = RunLoopAsync(SpaceWeatherInterval, FetchSpaceWeatherAsync, _cts.Token);
        _ = RunLoopAsync(BandInterval, FetchBandAsync, _cts.Token);
    }

    public void Stop() => _cts?.Cancel();

    /// <summary>
    /// Called by SettingsWindow after the user clicks Save.
    /// Rebuilds the location list from the new settings, applies
    /// section visibility to the ViewModel, switches to the default
    /// favorite, and triggers an immediate full refresh.
    /// No app restart required.
    /// </summary>
    public async Task ApplySettingsAsync(AppSettings newSettings)
    {
        // Update the stored settings reference
        _settings = newSettings;

        // Rebuild location list from the new favorites
        _locations = newSettings.ValidFavorites;
        _locationIndex = newSettings.DefaultFavoriteIndex(_locations);

        // Push section visibility / units changes to the popup VM
        Dispatch(() => _vm.ApplySettings(newSettings));

        // Switch to the appropriate location and refresh everything
        // (always use favorites after a settings save — predictable behaviour)
        SetCurrentLocationFromFavorites();
        await RefreshAllAsync();
    }

    public async Task RefreshAllAsync()
    {
        SetStatus("Refreshing…");
        await Task.WhenAll(FetchWeatherAsync(), FetchSpaceWeatherAsync(), FetchBandAsync());
        SetStatus("Idle");
        Dispatch(() => _vm.LastUpdated = DateTime.Now);
    }

    // ── Location management ───────────────────────────────────────────────────

    private async Task InitializeLocationAsync()
    {
        _locations = _settings.ValidFavorites;
        _locationIndex = _settings.DefaultFavoriteIndex(_locations);

        // Try geolocation if enabled
        if (_settings.UseGeolocation)
        {
            SetStatus("Locating…");
            var geo = await _geoSvc.GetLocationAsync();
            if (geo != null)
            {
                _currentLocation = geo;
                Dispatch(() =>
                {
                    _vm.LocationDisplay = $"📍 {geo.Name}";
                    _vm.CanCycleLocations = _locations.Count > 1;
                    _vm.UsingGeolocation = true;
                });
                await RefreshAllAsync();
                return;
            }
            Debug.WriteLine("[DataRefreshService] Geolocation failed, using default favorite");
        }

        SetCurrentLocationFromFavorites();
        await RefreshAllAsync();
    }

    private void SetCurrentLocationFromFavorites()
    {
        if (_locations.Count == 0) { SetStatus("No locations configured"); return; }
        _locationIndex = Math.Clamp(_locationIndex, 0, _locations.Count - 1);
        _currentLocation = _locations[_locationIndex];
        Dispatch(() =>
        {
            _vm.LocationDisplay = _currentLocation.Name;
            _vm.CanCycleLocations = _locations.Count > 1;
            _vm.UsingGeolocation = false;
        });
    }

    private void CycleLocation(int direction)
    {
        if (_locations.Count == 0) return;
        _locationIndex = ((_locationIndex + direction) % _locations.Count + _locations.Count) % _locations.Count;
        _currentLocation = _locations[_locationIndex];
        Dispatch(() =>
        {
            _vm.LocationDisplay = _currentLocation.Name;
            _vm.UsingGeolocation = false;
        });
        // Invalidate station cache by bumping to slightly different coords won't work;
        // WeatherService.InvalidateCacheIfLocationChanged handles it via parameter.
        _ = RefreshAllAsync();
    }

    // ── Per-source fetchers ────────────────────────────────────────────────────

    private async Task FetchWeatherAsync()
    {
        if (_currentLocation is null) return;
        try
        {
            var loc = _currentLocation;
            var data = await _weatherSvc.GetWeatherAsync(loc.Lat, loc.Lon, _settings.Units);
            Dispatch(() => _vm.Weather = data);

            RecordPressure(data.BarometricPressureInHg);
            UpdatePressureTrend();

            Dispatch(() => _vm.MoonPhase = SolarCalculator.CalcMoonPhase());

            if (!string.IsNullOrEmpty(data.IconUrl)) LoadWeatherIcon(data.IconUrl);

            var days = await _weatherSvc.GetDailyForecastDaysAsync(loc.Lat, loc.Lon, _settings.Units);
            Dispatch(() =>
            {
                _vm.ForecastDays.Clear();
                foreach (var d in days) _vm.ForecastDays.Add(d);
            });

            RecalcMigraineIndex();
        }
        catch (Exception ex) { LogError("Weather", ex); }
    }

    private async Task FetchSpaceWeatherAsync()
    {
        try
        {
            var data = await _swpcSvc.GetSpaceWeatherAsync();
            Dispatch(() => _vm.SpaceWeather = data);
            RecalcMigraineIndex();
        }
        catch (Exception ex) { LogError("SpaceWeather", ex); }
    }

    private async Task FetchBandAsync()
    {
        try
        {
            var result = await _bandSvc.GetBandConditionsAsync(
                fallbackKp: _vm.SpaceWeather.KpIndex,
                fallbackSfi: _vm.SpaceWeather.SolarFlux,
                fallbackForecastKp: _vm.SpaceWeather.ForecastKp);
            Dispatch(() =>
            {
                _vm.BandConditions = result.BandConditions;
                _vm.Sunspots = result.Sunspots;
                _vm.SunspotsColor = result.SunspotsColor;
                _vm.AIndex = result.AIndex;
                _vm.AIndexColor = result.AIndexColor;
                _vm.Bz = result.Bz;
                _vm.BzFormatted = result.BzFormatted;
                _vm.BzColor = result.BzColor;
                _vm.AuroraVisible = result.AuroraVisible;
                _vm.AuroraDisplay = result.AuroraDisplay;
                _vm.AuroraColor = result.AuroraColor;
                _vm.MufDisplay = result.MufDisplay;
                _vm.MufColor = result.MufColor;
            });
        }
        catch (Exception ex) { LogError("BandConditions", ex); }
    }

    // ── Icon ──────────────────────────────────────────────────────────────────

    //private async Task LoadWeatherIconAsync(string url)
    //{
    //    try
    //    {
    //        url = url.Replace("size=small", "size=medium");
    //        var bytes = await IconHttp.GetByteArrayAsync(url);
    //        Dispatch(() =>
    //        {
    //            var bmi = new BitmapImage();
    //            bmi.BeginInit();
    //            bmi.StreamSource = new MemoryStream(bytes);
    //            bmi.CacheOption = BitmapCacheOption.OnLoad;
    //            bmi.EndInit();
    //            bmi.Freeze();
    //            _vm.WeatherIconSource = bmi;
    //        });
    //    }
    //    catch (Exception ex) { Debug.WriteLine($"[DataRefreshService] Icon: {ex.Message}"); }
    //}

    private void LoadWeatherIcon(string url)
    {
        if (string.IsNullOrEmpty(url)) return;
        try
        {
            // Upgrade to medium (≈86×86 px) — NWS serves small by default
            url = url.Contains("size=")
                ? System.Text.RegularExpressions.Regex.Replace(url, @"size=\w+", "size=medium")
                : url + (url.Contains("?") ? "&" : "?") + "size=medium";

            Dispatch(() =>
            {
                try
                {
                    _vm.WeatherIconSource = new BitmapImage(new Uri(url));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Icon] {ex.Message}");
                }
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Icon] {ex.Message}");
        }
    }

    // ── Pressure ───────────────────────────────────────────────────────────────

    private void RecordPressure(double inHg)
    {
        if (inHg <= 0) return;
        _pressureHistory.Enqueue(inHg);
        while (_pressureHistory.Count > MaxPressureHistory) _pressureHistory.Dequeue();
    }

    private double PressureDelta() =>
        _pressureHistory.Count < 2 ? 0
        : _pressureHistory.Peek() - _pressureHistory.Last();

    private void UpdatePressureTrend()
    {
        double diff = _pressureHistory.Count > 1
            ? _pressureHistory.Last() - _pressureHistory.Peek() : 0;
        string s = diff > 0.03 ? "↑" : diff < -0.03 ? "↓" : "=";
        string c = diff > 0.03 ? "#44cc44" : diff < -0.03 ? "#ff6644" : "#aaaaaa";
        Dispatch(() => { _vm.PressureTrend = s; _vm.PressureTrendColor = c; });
    }

    // ── Migraine Index ─────────────────────────────────────────────────────────

    private void RecalcMigraineIndex()
    {
        var result = MigraineCalculator.Calculate(
            cfg: _mxCfg,
            kp: _vm.SpaceWeather.KpIndex,
            pressureDelta: PressureDelta(),
            electronFlux: _vm.SpaceWeather.ElectronFlux,
            protonFlux: _vm.SpaceWeather.ProtonFlux,
            windSpeedMph: _vm.Weather.WindSpeedMph,
            forecastTempSwingF: _vm.Weather.ForecastTempSwingF);
        Dispatch(() => _vm.MigraineIndex = result);

        var moon = _vm.MoonPhase;
        _log.LogIfChanged(
            score: result.Score, level: result.Label,
            kp: _vm.SpaceWeather.KpIndex, forecastKp: _vm.SpaceWeather.ForecastKp,
            sfi: _vm.SpaceWeather.SolarFlux, xrayClass: _vm.SpaceWeather.XRayClass,
            electronFlux: _vm.SpaceWeather.ElectronFlux, protonFlux: _vm.SpaceWeather.ProtonFlux,
            solarWindSpeed: _vm.SpaceWeather.SolarWindSpeed,
            pressureInHg: _pressureHistory.Count > 0 ? _pressureHistory.Last() : 0,
            pressureTrend: _vm.PressureTrend,
            tempSwingF: _vm.Weather.ForecastTempSwingF, windSpeedMph: _vm.Weather.WindSpeedMph,
            moonPhase: moon.PhaseName, moonAgeDays: moon.AgeDays, moonIllumPct: moon.IllumPct,
            auroraVisible: _vm.AuroraVisible);
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static async Task RunLoopAsync(TimeSpan interval, Func<Task> fetch, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(ct)) await fetch();
    }

    private void Dispatch(Action a) =>
        System.Windows.Application.Current.Dispatcher.Invoke(a);
    private void SetStatus(string msg) => Dispatch(() => _vm.StatusMessage = msg);
    private static void LogError(string src, Exception ex) =>
        Debug.WriteLine($"[DataRefreshService] {src}: {ex.Message}");
}