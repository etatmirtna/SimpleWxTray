/* ══════════════════════════════════════════════════════════════
   Views/SettingsWindow.xaml.cs  — REPLACE (Phase 4)
   Changes:
     • FavoriteSlot now extends ObservableObject so lat/lon fields
       update in the UI without needing a CollectionChanged event
     • SettingsViewModel has an AsyncRelayCommand<FavoriteSlot>
       LookupCommand that calls GeocodingService
     • Save_Click calls ApplySettingsAsync (hot-reload)
   ══════════════════════════════════════════════════════════════ */
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleWxTray.Models;
using SimpleWxTray.Services;
using SimpleWxTray.ViewModels;

namespace SimpleWxTray.Views;

// ── Window code-behind ─────────────────────────────────────────────────────

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _editVm;
    private readonly TrayPopupViewModel _trayVm;
    private readonly DataRefreshService? _refreshSvc;

    public SettingsWindow(
        AppSettings current,
        TrayPopupViewModel trayVm,
        DataRefreshService? refreshSvc = null)
    {
        _trayVm = trayVm;
        _refreshSvc = refreshSvc;
        _editVm = new SettingsViewModel(current);
        DataContext = _editVm;
        InitializeComponent();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var updated = _editVm.ToAppSettings();
        updated.Save();
        _trayVm.ApplySettings(updated);

        // Hot-reload: re-build location list + refresh immediately.
        // Fire-and-forget so the dialog closes right away.
        if (_refreshSvc != null)
            _ = _refreshSvc.ApplySettingsAsync(updated);

        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}

// ── SettingsViewModel ──────────────────────────────────────────────────────