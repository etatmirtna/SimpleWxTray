// ══════════════════════════════════════════════════════════════
// Models/BandConditions.cs  — REPLACE EXISTING FILE
// Updated to match SimpleWx desklet's 7-band layout:
//   80m | 40m | 30/20m | 17/15m | 12/10m | 6m | 2m
// Condition values: Good | Fair | Poor | Closed | Aurora | Es?
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class BandEntry
{
    public string Band { get; set; } = string.Empty;
    public string Condition { get; set; } = "--";
}

public class BandConditions
{
    public List<BandEntry> Bands { get; set; } = new();
    public DateTime ObservationTime { get; set; }
    public bool IsDay { get; set; } = true;

    public static BandConditions Placeholder => new()
    {
        Bands = new List<BandEntry>
        {
            new() { Band = "80m"    },
            new() { Band = "40m"    },
            new() { Band = "30/20m" },
            new() { Band = "17/15m" },
            new() { Band = "12/10m" },
            new() { Band = "6m"     },
            new() { Band = "2m"     },
        }
    };
}