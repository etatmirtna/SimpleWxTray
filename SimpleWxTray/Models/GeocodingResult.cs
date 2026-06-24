// ══════════════════════════════════════════════════════════════
// Models/GeocodingResult.cs  — NEW FILE
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class GeocodingResult
{
    public double Lat { get; init; }
    public double Lon { get; init; }

    /// <summary>Tidied display name e.g. "Bellefontaine, OH".</summary>
    public string DisplayName { get; init; } = string.Empty;
}