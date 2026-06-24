/* ══════════════════════════════════════════════════════════════
   App.xaml.cs  — REPLACE (Phase 3)
   Wires all commands → info windows, context menu, first-run disclaimer.
   ══════════════════════════════════════════════════════════════ */
using System.Windows;
using Hardcodet.Wpf.TaskbarNotification;
using SimpleWxTray.Models;
using SimpleWxTray.Services;
using SimpleWxTray.ViewModels;
using SimpleWxTray.Views;

namespace SimpleWxTray;

public partial class App : Application
{
    private TaskbarIcon? _trayIcon;
    private Views.TrayPopupWindow? _popup;
    private TrayPopupViewModel _vm = null!;
    private DataRefreshService _svc = null!;
    private AppSettings _settings = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _settings = AppSettings.Load();
        _vm = new TrayPopupViewModel(_settings);
        _svc = new DataRefreshService(_vm, _settings);

        // ── Wire VM events to window creation ─────────────────────────────
        _vm.SettingsRequested += OpenSettings;
        _vm.AttributionsRequested += () => new AttributionsWindow().ShowDialog();
        _vm.DisclaimerRequested += () => new DisclaimerWindow(_settings).ShowDialog();
        _vm.MigraineExplainRequested += () =>
            new MigraineExplainWindow(MigraineConfig.Load()).ShowDialog();
        _vm.RefreshRequested += () => _ = _svc.RefreshAllAsync();
        _vm.ExitRequested += () => Shutdown();

        // ── Popup window ──────────────────────────────────────────────────
        _popup = new Views.TrayPopupWindow { DataContext = _vm };
        _popup.SizeChanged += (_, _) => RepositionPopup();

        // ── Tray icon ─────────────────────────────────────────────────────
        _trayIcon = new TaskbarIcon
        {
            Icon = new System.Drawing.Icon("Assets/tray_icon.ico"),
            ToolTipText = "SimpleWxTray"
        };
        _trayIcon.TrayLeftMouseDown += (_, _) => TogglePopup();

        // ── Context menu ──────────────────────────────────────────────────
        var menu = new System.Windows.Controls.ContextMenu();
        void AddItem(string header, System.Windows.Input.ICommand cmd)
        {
            var item = new System.Windows.Controls.MenuItem { Header = header, Command = cmd };
            menu.Items.Add(item);
        }
        AddItem("Refresh Now", _vm.RequestRefreshCommand);
        menu.Items.Add(new System.Windows.Controls.Separator());
        AddItem("Settings…", _vm.OpenSettingsCommand);
        AddItem("Attributions", _vm.OpenAttributionsCommand);
        AddItem("Disclaimer", _vm.OpenDisclaimerCommand);
        menu.Items.Add(new System.Windows.Controls.Separator());
        AddItem("Exit", _vm.RequestExitCommand);
        _trayIcon.ContextMenu = menu;

        // ── Start fetching ────────────────────────────────────────────────
        _svc.Start();

        // ── First-run disclaimer ──────────────────────────────────────────
        if (!_settings.DisclaimerAcknowledged)
        {
            Dispatcher.InvokeAsync(() =>
            {
                new DisclaimerWindow(_settings).ShowDialog();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void TogglePopup()
    {
        if (_popup is null) return;
        if (_popup.IsVisible) { _popup.Hide(); return; }
        RepositionPopup();
        _popup.Show();
        _popup.Activate();
    }

    private void RepositionPopup()
    {
        if (_popup is null) return;
        var area = SystemParameters.WorkArea;
        double h = _popup.ActualHeight > 0 ? _popup.ActualHeight : _popup.Height;
        _popup.Left = area.Right - _popup.Width - 16;
        _popup.Top = area.Bottom - h - 16;
    }

    private void OpenSettings()
    {
        new SettingsWindow(_settings, _vm, _svc).ShowDialog();
        // Re-read persisted settings in case Save was clicked
        _settings = AppSettings.Load();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _svc.Stop();
        base.OnExit(e);
    }
}