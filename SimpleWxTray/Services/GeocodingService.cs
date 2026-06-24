// ══════════════════════════════════════════════════════════════
// Services/GeocodingService.cs  — NEW FILE
//
// Free city-name → lat/lon lookup via Nominatim (OpenStreetMap).
// No API key needed.  Usage policy: max 1 request/second, which
// is fine for interactive settings use.  User-Agent required.
//
// Accepts any format the user types:
//   "Bellefontaine, OH"
//   "Bellefontaine Ohio"
//   "Columbus"
//   "Paris, France"
// ══════════════════════════════════════════════════════════════
using SimpleWxTray.Models;
using SimpleWxTray.Services;
using SimpleWxTray.Models;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace SimpleWxTray.Services;

public static class GeocodingService
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("https://nominatim.openstreetmap.org/"),
        Timeout = TimeSpan.FromSeconds(10),
        DefaultRequestHeaders =
        {
            // Nominatim policy requires an identifying User-Agent
            { "User-Agent", "(SimpleWxTray, WD8TA/Columbus-OH)" }
        }
    };

    /// <summary>
    /// Looks up <paramref name="query"/> (city name, "City, State", etc.)
    /// and returns the first matching result, or null on failure / no match.
    /// </summary>
    public static async Task<GeocodingResult?> LookupAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        try
        {
            var encoded = Uri.EscapeDataString(query.Trim());
            // limit=1 — we only want the best match
            var results = await Http.GetFromJsonAsync<List<NominatimResult>>(
                $"search?q={encoded}&format=json&limit=1&addressdetails=1");

            var first = results?.FirstOrDefault();
            if (first is null) return null;

            if (!double.TryParse(first.Lat, NumberStyles.Any, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(first.Lon, NumberStyles.Any, CultureInfo.InvariantCulture, out var lon))
                return null;

            // Build a tidy "City, State" display name where possible
            string display = BuildDisplayName(first) ?? query.Trim();

            return new GeocodingResult { Lat = lat, Lon = lon, DisplayName = display };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[GeocodingService] {ex.Message}");
            return null;
        }
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Trims the verbose Nominatim display name down to "City, State" or
    /// "City, Country" — much friendlier than "Bellefontaine, Logan County,
    /// Ohio, United States" for a location name field.
    /// </summary>
    private static string? BuildDisplayName(NominatimResult r)
    {
        var addr = r.Address;
        if (addr is null) return r.DisplayName;

        // City-level name: city → town → village → hamlet → county
        string? city = addr.City ?? addr.Town ?? addr.Village ?? addr.Hamlet ?? addr.County;
        if (city is null) return r.DisplayName;

        // State abbreviation for US; otherwise country
        string? region = addr.StateCode?.ToUpperInvariant() ?? addr.State ?? addr.Country;
        return region is null ? city : $"{city}, {region}";
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────

    private record NominatimResult(
        [property: JsonPropertyName("lat")] string? Lat,
        [property: JsonPropertyName("lon")] string? Lon,
        [property: JsonPropertyName("display_name")] string? DisplayName,
        [property: JsonPropertyName("type")] string? Type,
        [property: JsonPropertyName("address")] NominatimAddress? Address);

    private record NominatimAddress(
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("town")] string? Town,
        [property: JsonPropertyName("village")] string? Village,
        [property: JsonPropertyName("hamlet")] string? Hamlet,
        [property: JsonPropertyName("county")] string? County,
        [property: JsonPropertyName("state")] string? State,
        [property: JsonPropertyName("state_code")] string? StateCode,
        [property: JsonPropertyName("country")] string? Country);
}