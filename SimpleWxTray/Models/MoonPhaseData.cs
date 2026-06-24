// ══════════════════════════════════════════════════════════════
// Models/MoonPhaseData.cs  — NEW FILE
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class MoonPhaseData
{
    public double AgeDays { get; set; }
    public double Illumination { get; set; }
    public int IllumPct { get; set; }
    public string PhaseName { get; set; } = "--";
    public string PhaseEmoji { get; set; } = "🌑";

    public static MoonPhaseData Placeholder => new()
    {
        AgeDays = 0,
        Illumination = 0,
        IllumPct = 0,
        PhaseName = "--",
        PhaseEmoji = "🌑"
    };
}
