namespace SimpleWxTray.Models;

/// <summary>
/// Result of the Migraine Index calculation.
/// Score is a discrete integer accumulator; Label is the risk bucket.
/// Factors lists every condition that contributed to the score.
///
/// IndexValue and RiskLevel are kept for backward compatibility with the
/// existing XAML bindings — they just delegate to Score and Label.
/// </summary>
public class MigraineIndex
{
    public int Score { get; set; }
    public string Label { get; set; } = "Low";
    public List<string> Factors { get; set; } = new();

    /// <summary>
    /// Human-readable factor summary for the popup ToolTip.
    /// e.g. "Kp 6.2 (severe storm)  ·  New Moon window"
    /// </summary>
    public string FactorsSummary => Factors.Count > 0 ? string.Join("  ·  ", Factors) : "No significant factors";

    public static MigraineIndex Placeholder => new()
    {
        Score = 0,
        Label = "Low",
        Factors = new()
    };
}