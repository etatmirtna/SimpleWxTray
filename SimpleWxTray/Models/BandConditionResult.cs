// ══════════════════════════════════════════════════════════════
// Models/BandConditionResult.cs  — REPLACE (Phase 2)
// Adds MufMhz, MufDisplay, MufColor from HamQSL mufde tag.
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class BandConditionResult
{
    public BandConditions BandConditions { get; init; } = BandConditions.Placeholder;

    // HamQSL solar data
    public int Sunspots { get; init; }
    public string SunspotsColor { get; init; } = "#CCCCCC";
    public int AIndex { get; init; }
    public string AIndexColor { get; init; } = "#CCCCCC";
    public double Bz { get; init; }
    public string BzFormatted { get; init; } = "--";
    public string BzColor { get; init; } = "#CCCCCC";

    // Aurora
    public bool AuroraVisible { get; init; }
    public double AuroraLatDeg { get; init; }
    public string AuroraDisplay { get; init; } = "--";
    public string AuroraColor { get; init; } = "#888888";

    // MUF (Phase 2 — from HamQSL <mufde> tag)
    // MufMhz = 0 means no data available.
    public double MufMhz { get; init; }
    public string MufDisplay { get; init; } = "MUF = No Report";
    public string MufColor { get; init; } = "#888888";
}