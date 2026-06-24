// ══════════════════════════════════════════════════════════════
// ViewModels/TrayPopupViewModel.cs  — REPLACE (Phase 3)
// ══════════════════════════════════════════════════════════════
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleWxTray.Models;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;

namespace SimpleWxTray.ViewModels;

public partial class TrayPopupViewModel : ObservableObject
{
    // ── Settings (injected, kept current) ────────────────────────────────────
    public AppSettings Settings { get; private set; }

    public TrayPopupViewModel(AppSettings settings)
    {
        Settings = settings;
        // Init section visibility from settings
        ShowSpaceWx = settings.ShowSpaceWx;
        ShowBandConds = settings.ShowBandConds;
        Show7Day = settings.Show7Day;
        ShowMigraine = settings.ShowMigraine;
    }

    // ── Core models ───────────────────────────────────────────────────────────
    [ObservableProperty] private WeatherData _weather = WeatherData.Placeholder;
    [ObservableProperty] private SpaceWeatherData _spaceWeather = SpaceWeatherData.Placeholder;
    [ObservableProperty] private BandConditions _bandConditions = BandConditions.Placeholder;
    [ObservableProperty] private MigraineIndex _migraineIndex = MigraineIndex.Placeholder;

    // ── Status ────────────────────────────────────────────────────────────────
    [ObservableProperty] private DateTime _lastUpdated = DateTime.Now;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private string _statusMessage = "Initializing…";

    // ── Weather icon ──────────────────────────────────────────────────────────
    [ObservableProperty] private ImageSource? _weatherIconSource;

    // ── Pressure trend ────────────────────────────────────────────────────────
    [ObservableProperty] private string _pressureTrend = "=";
    [ObservableProperty] private string _pressureTrendColor = "#AAAAAA";

    // ── Moon phase ────────────────────────────────────────────────────────────
    [ObservableProperty] private MoonPhaseData _moonPhase = MoonPhaseData.Placeholder;

    // ── HamQSL solar data ─────────────────────────────────────────────────────
    [ObservableProperty] private int _sunspots = 0;
    [ObservableProperty] private string _sunspotsColor = "#CCCCCC";
    [ObservableProperty] private int _aIndex = 0;
    [ObservableProperty] private string _aIndexColor = "#CCCCCC";
    [ObservableProperty] private double _bz = 0;
    [ObservableProperty] private string _bzFormatted = "--";
    [ObservableProperty] private string _bzColor = "#CCCCCC";
    [ObservableProperty] private bool _auroraVisible = false;
    [ObservableProperty] private string _auroraDisplay = "--";
    [ObservableProperty] private string _auroraColor = "#888888";

    // ── MUF ───────────────────────────────────────────────────────────────────
    [ObservableProperty] private string _mufDisplay = "MUF = --";
    [ObservableProperty] private string _mufColor = "#888888";

    // ── 7-day forecast strip ──────────────────────────────────────────────────
    [ObservableProperty]
    private ObservableCollection<ForecastDay> _forecastDays = new();

    [ObservableProperty] private bool _dayDetailVisible = false;
    [ObservableProperty] private string _selectedDayForecast = string.Empty;

    [RelayCommand]
    private void ShowDayDetail(ForecastDay? day)
    {
        if (day is null) return;
        if (DayDetailVisible && SelectedDayForecast == day.DetailedForecast)
        { DayDetailVisible = false; return; }
        SelectedDayForecast = day.DetailedForecast;
        DayDetailVisible = true;
    }

    // ── Location nav (Phase 3) ────────────────────────────────────────────────
    [ObservableProperty] private string _locationDisplay = "Columbus, OH";
    [ObservableProperty] private bool _canCycleLocations = false;
    [ObservableProperty] private bool _usingGeolocation = false;

    // ── Section visibility (Phase 3) ──────────────────────────────────────────
    [ObservableProperty] private bool _showSpaceWx = true;
    [ObservableProperty] private bool _showBandConds = true;
    [ObservableProperty] private bool _show7Day = true;
    [ObservableProperty] private bool _showMigraine = true;

    // ── Events → App.xaml.cs opens windows (avoids WPF types in VM) ──────────
    public event Action? SettingsRequested;
    public event Action? AttributionsRequested;
    public event Action? DisclaimerRequested;
    public event Action? MigraineExplainRequested;
    public event Action? RefreshRequested;
    public event Action? ExitRequested;
    public event Action<int>? LocationCycleRequested;   // direction: -1 or +1

    [RelayCommand] private void OpenSettings() => SettingsRequested?.Invoke();
    [RelayCommand] private void OpenAttributions() => AttributionsRequested?.Invoke();
    [RelayCommand] private void OpenDisclaimer() => DisclaimerRequested?.Invoke();
    [RelayCommand] private void OpenMigraineExplain() => MigraineExplainRequested?.Invoke();
    [RelayCommand] private void RequestRefresh() => RefreshRequested?.Invoke();
    [RelayCommand] private void RequestExit() => ExitRequested?.Invoke();
    [RelayCommand] private void PrevLocation() => LocationCycleRequested?.Invoke(-1);
    [RelayCommand] private void NextLocation() => LocationCycleRequested?.Invoke(+1);
    [RelayCommand] private void OpenSpaceWxNews() => Process.Start(new ProcessStartInfo("https://spaceweathernews.com") { UseShellExecute = true });

    // ── Settings apply (called after SettingsWindow saves) ───────────────────
    public void ApplySettings(AppSettings updated)
    {
        Settings = updated;
        ShowSpaceWx = updated.ShowSpaceWx;
        ShowBandConds = updated.ShowBandConds;
        Show7Day = updated.Show7Day;
        ShowMigraine = updated.ShowMigraine;
    }
}