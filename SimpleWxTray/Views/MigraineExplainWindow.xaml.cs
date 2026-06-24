/* ══════════════════════════════════════════════════════════════
   Views/MigraineExplainWindow.xaml.cs  — NEW FILE
   Port of desklet's _buildMxExplanation().
   Reads live values from MigraineConfig so thresholds reflect
   any user customisation of migraine.json.
   ══════════════════════════════════════════════════════════════ */
using System.Windows;
using SimpleWxTray.Models;

namespace SimpleWxTray.Views;

public partial class MigraineExplainWindow : Window
{
    public MigraineExplainWindow(MigraineConfig mx)
    {
        InitializeComponent();
        ContentBlock.Text = BuildExplanation(mx);
    }

    // Direct port of desklet's _buildMxExplanation()
    private static string BuildExplanation(MigraineConfig mx) => $"""
        The index scores environmental and space weather
        factors associated with migraine triggers.
        Scores are summed to produce the overall level.
 
        Pressure drop mild  (>{mx.PressureDropMild:F2}" inHg):  +{mx.ScorePressureMild}
        Pressure drop sharp (>{mx.PressureDropSharp:F2}" inHg): +{mx.ScorePressureSharp}
        K-index ≥ {mx.KpThresholdMild} (Active):               +{mx.ScoreKpMild}
        K-index ≥ {mx.KpThresholdSevere} (Storm):              +{mx.ScoreKpSevere}
        Electron flux ≥ {mx.ElectronElevated:N0}:             +{mx.ScoreElectron}
        Proton flux ≥ {mx.ProtonElevated} pfu:                 +{mx.ScoreProton}
        Temp swing ≥ {mx.TempSwing}°F:                         +{mx.ScoreTempSwing}
        Wind ≥ {mx.WindHigh} mph:                              +{mx.ScoreWind}
        New Moon window (±{mx.MoonNewWindow} days):             +{mx.ScoreMoonNew}
        Full Moon window (±{mx.MoonFullWindow} days):           +{mx.ScoreMoonFull}
        Aurora visible at your latitude:                        +{mx.ScoreAurora}
 
        Score 0-2: Low  |  3-5: Moderate
        Score 6-8: Elevated  |  9+: High
 
        ⚠  Not a medical device. See Disclaimer.
        """;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}