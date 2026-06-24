// ══════════════════════════════════════════════════════════════
// Services/GeolocationService.cs  — NEW FILE
//
// Port of desklet's _geolocate() using ip-api.com from config.json.
// Returns null on any failure so caller falls back to default favorite.
// ══════════════════════════════════════════════════════════════
using SimpleWxTray.Models;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace SimpleWxTray.Services;

public class GeolocationService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    /// <summary>
    /// Resolves current location via ip-api.com (matches desklet config.json endpoint).
    /// Returns null if geolocation fails — caller should fall back to default favorite.
    /// </summary>
    public async Task<FavoriteLocation?> GetLocationAsync()
    {
        try
        {
            var result = await Http.GetFromJsonAsync<IpApiResponse>("http://ip-api.com/json/");
            if (result?.Status == "success" &&
                !string.IsNullOrEmpty(result.City) &&
                result.Lat != 0)
            {
                return new FavoriteLocation
                {
                    Name = $"{result.City}, {result.RegionName}",
                    Lat = result.Lat,
                    Lon = result.Lon
                };
            }
            System.Diagnostics.Debug.WriteLine($"[Geolocation] Non-success: {result?.Message}");
            return null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Geolocation] Failed: {ex.Message}");
            return null;
        }
    }

    private record IpApiResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("regionName")] string? RegionName,
        [property: JsonPropertyName("lat")] double Lat,
        [property: JsonPropertyName("lon")] double Lon,
        [property: JsonPropertyName("message")] string? Message);
}