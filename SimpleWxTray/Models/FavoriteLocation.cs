// ══════════════════════════════════════════════════════════════
// Models/FavoriteLocation.cs  — NEW FILE
// ══════════════════════════════════════════════════════════════
using System.Text.Json.Serialization;

namespace SimpleWxTray.Models;

public class FavoriteLocation
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("lat")] public double Lat { get; set; }
    [JsonPropertyName("lon")] public double Lon { get; set; }

    [JsonIgnore]
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Name) && (Lat != 0 || Lon != 0);

    public override string ToString() => Name;
}