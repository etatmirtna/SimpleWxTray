using SimpleWxTray.Models;

namespace SimpleWxTray.Services;

/// <summary>
/// Pure calculation engine for the Migraine Index.
/// Faithfully ports SimpleWx's _updateMigraineIndicator() to C#.
///
/// All inputs are value types — no service dependencies, fully testable in isolation.
/// The caller (DataRefreshService) is responsible for supplying current readings
/// and the pressure delta derived from the history queue.
/// </summary>
public static class MigraineCalculator
{
    // Columbus, OH — used for aurora latitude threshold
    private const double QthLatitudeDeg = 39.96;

    // Moon phase reference: known new moon Jan 6, 2000 18:14 UTC (J2000 epoch)
    private static readonly DateTime ReferenceNewMoon =
        new(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
    private const double SynodicPeriod = 29.53059;  // days

    // ── Public API ─────────────────────────────────────────────────────────────

    /// <param name="cfg">Loaded migraine config (thresholds + weights)</param>
    /// <param name="kp">Current Kp index</param>
    /// <param name="pressureDelta">oldest_reading - newest_reading in inHg.
    ///   Positive value means pressure has fallen (dropping = risk factor).</param>
    /// <param name="electronFlux">Integral electron flux >2 MeV in pfu</param>
    /// <param name="protonFlux">Integral proton flux >10 MeV in pfu</param>
    /// <param name="windSpeedMph">Current surface wind in mph</param>
    /// <param name="forecastTempSwingF">Max − min temperature over 24-hr forecast in °F</param>
    public static MigraineIndex Calculate(
        MigraineConfig cfg,
        double kp,
        double pressureDelta,
        double electronFlux,
        double protonFlux,
        double windSpeedMph,
        double forecastTempSwingF)
    {
        int score = 0;
        var factors = new List<string>();

        // ── Barometric pressure trend ──────────────────────────────────────────
        if (pressureDelta > cfg.PressureDropSharp)
        {
            score += cfg.ScorePressureMild + cfg.ScorePressureSharp;
            factors.Add("Pressure ↓ sharply");
        }
        else if (pressureDelta > cfg.PressureDropMild)
        {
            score += cfg.ScorePressureMild;
            factors.Add("Pressure ↓");
        }

        // ── Kp / geomagnetic ──────────────────────────────────────────────────
        if (kp >= cfg.KpThresholdSevere)
        {
            score += cfg.ScoreKpMild + cfg.ScoreKpSevere;
            factors.Add($"Kp {kp:F1} (severe storm)");
        }
        else if (kp >= cfg.KpThresholdMild)
        {
            score += cfg.ScoreKpMild;
            factors.Add($"Kp {kp:F1} (active)");
        }

        // ── Electron flux ─────────────────────────────────────────────────────
        if (electronFlux >= cfg.ElectronElevated)
        {
            score += cfg.ScoreElectron;
            factors.Add("e⁻ flux elevated");
        }

        // ── Proton flux ───────────────────────────────────────────────────────
        if (protonFlux >= cfg.ProtonElevated)
        {
            score += cfg.ScoreProton;
            factors.Add("p⁺ flux elevated");
        }

        // ── Terrestrial wind ──────────────────────────────────────────────────
        if (windSpeedMph >= cfg.WindHigh)
        {
            score += cfg.ScoreWind;
            factors.Add($"Wind {windSpeedMph:F0} mph");
        }

        // ── Moon phase ────────────────────────────────────────────────────────
        var moonAge = MoonAgeDays();
        var nearNew = moonAge < cfg.MoonNewWindow
                    || moonAge > (SynodicPeriod - cfg.MoonNewWindow);
        var nearFull = Math.Abs(moonAge - 14.77) < cfg.MoonFullWindow;

        if (nearNew)
        {
            score += cfg.ScoreMoonNew;
            factors.Add("New Moon window");
        }
        if (nearFull)
        {
            score += cfg.ScoreMoonFull;
            factors.Add("Full Moon window");
        }

        // ── Aurora visibility ─────────────────────────────────────────────────
        if (IsAuroraVisible(kp))
        {
            score += cfg.ScoreAurora;
            factors.Add("Aurora at your latitude");
        }

        // ── Temperature swing ─────────────────────────────────────────────────
        if (forecastTempSwingF >= cfg.TempSwing)
        {
            score += cfg.ScoreTempSwing;
            factors.Add($"Temp swing {forecastTempSwingF:F0}°F");
        }

        // ── Map score to risk label (matches SimpleWx thresholds exactly) ──────
        var label = score switch
        {
            <= 2 => "Low",
            <= 5 => "Moderate",
            <= 8 => "Elevated",
            _ => "High"
        };

        return new MigraineIndex
        {
            Score = score,
            Label = label,
            Factors = factors
        };
    }

    // ── Astronomical helpers ───────────────────────────────────────────────────

    /// <summary>
    /// Current moon age in days since last new moon.
    ///   0       = new moon
    ///   ~14.77  = full moon
    ///   ~29.53  = next new moon
    ///
    /// Uses the J2000 reference new moon (Jan 6 2000, 18:14 UTC).
    /// Accurate to within ~1 hour for several decades either side of 2000.
    /// </summary>
    public static double MoonAgeDays()
    {
        var days = (DateTime.UtcNow - ReferenceNewMoon).TotalDays % SynodicPeriod;
        return days < 0 ? days + SynodicPeriod : days;
    }

    /// <summary>
    /// Estimates whether aurora is visible at the QTH using NOAA's
    /// Kp-to-auroral-boundary mapping.
    ///
    /// Auroral oval equatorial boundary ≈ 67° − 4.7°×Kp (rough linear fit).
    /// For Columbus at 40°N: boundary reaches 40° when Kp ≈ 5.7, so we use
    /// Kp ≥ 6 (G2) as the practical threshold — conservative but defensible.
    ///
    /// If your QTH latitude is different this is the one line to adjust.
    /// </summary>
    public static bool IsAuroraVisible(double kp)
    {
        var auroralBoundaryDeg = 67.0 - 4.7 * kp;
        return auroralBoundaryDeg <= QthLatitudeDeg;
    }
}
