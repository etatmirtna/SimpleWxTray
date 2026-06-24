using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleWxTray.Models;
using SimpleWxTray.Services;
using System.Globalization;

public class SettingsViewModel
{
    public bool UseGeolocation { get; set; }
    public bool IsUnitF { get; set; }
    public bool IsUnitC { get => !IsUnitF; set => IsUnitF = !value; }
    public int RefreshInterval { get; set; }
    public int DefaultFavorite { get; set; }
    public bool ShowSpaceWx { get; set; }
    public bool ShowBandConds { get; set; }
    public bool Show7Day { get; set; }
    public bool ShowMigraine { get; set; }
    public bool DisclaimerAck { get; set; }

    public List<FavoriteSlot> Favorites { get; set; } = new();

    /// <summary>
    /// AsyncRelayCommand so the UI stays responsive while the geocoder runs.
    /// Bound in XAML via DataContext.LookupCommand with CommandParameter={Binding}.
    /// </summary>
    public AsyncRelayCommand<FavoriteSlot> LookupCommand { get; }

    public SettingsViewModel(AppSettings src)
    {
        UseGeolocation = src.UseGeolocation;
        IsUnitF = src.Units != "C";
        RefreshInterval = src.RefreshInterval;
        DefaultFavorite = src.DefaultFavorite;
        ShowSpaceWx = src.ShowSpaceWx;
        ShowBandConds = src.ShowBandConds;
        Show7Day = src.Show7Day;
        ShowMigraine = src.ShowMigraine;
        DisclaimerAck = src.DisclaimerAcknowledged;

        for (int i = 0; i < 5; i++)
        {
            var fav = i < src.Favorites.Count ? src.Favorites[i] : new FavoriteLocation();
            Favorites.Add(new FavoriteSlot
            {
                SlotNumber = i + 1,
                Name = fav.Name,
                LatStr = fav.Lat != 0 ? fav.Lat.ToString("F4", CultureInfo.InvariantCulture) : "",
                LonStr = fav.Lon != 0 ? fav.Lon.ToString("F4", CultureInfo.InvariantCulture) : "",
            });
        }

        LookupCommand = new AsyncRelayCommand<FavoriteSlot>(LookupSlotAsync);
    }

    public AppSettings ToAppSettings()
    {
        var favs = Favorites.Select(s => new FavoriteLocation
        {
            Name = s.Name.Trim(),
            Lat = double.TryParse(s.LatStr, NumberStyles.Any,
                       CultureInfo.InvariantCulture, out var lat) ? lat : 0,
            Lon = double.TryParse(s.LonStr, NumberStyles.Any,
                       CultureInfo.InvariantCulture, out var lon) ? lon : 0,
        }).ToList();

        return new AppSettings
        {
            UseGeolocation = UseGeolocation,
            Units = IsUnitF ? "F" : "C",
            RefreshInterval = Math.Clamp(RefreshInterval, 10, 120),
            DefaultFavorite = Math.Clamp(DefaultFavorite, 1, 5),
            ShowSpaceWx = ShowSpaceWx,
            ShowBandConds = ShowBandConds,
            Show7Day = Show7Day,
            ShowMigraine = ShowMigraine,
            DisclaimerAcknowledged = DisclaimerAck,
            Favorites = favs
        };
    }

    // ── Geocoding ──────────────────────────────────────────────────────────

    private async Task LookupSlotAsync(FavoriteSlot? slot)
    {
        if (slot is null || string.IsNullOrWhiteSpace(slot.Name)) return;

        slot.IsLooking = true;
        slot.LookupStatus = "Looking up…";

        try
        {
            var result = await GeocodingService.LookupAsync(slot.Name);

            if (result != null)
            {
                // Fill coordinates
                slot.LatStr = result.Lat.ToString("F4", CultureInfo.InvariantCulture);
                slot.LonStr = result.Lon.ToString("F4", CultureInfo.InvariantCulture);

                // Optionally update the name to the tidied version Nominatim returns
                // Only overwrite if user left the name as the raw search query
                if (string.Equals(slot.Name.Trim(), result.DisplayName,
                    StringComparison.OrdinalIgnoreCase) == false &&
                    !string.IsNullOrEmpty(result.DisplayName))
                {
                    // Keep the user's name — they may have typed exactly what they want.
                    // Just confirm success.
                    slot.LookupStatus = $"✓  {result.DisplayName}";
                }
                else
                {
                    slot.LookupStatus = "✓";
                }
            }
            else
            {
                slot.LookupStatus = "Not found — try a more specific name";
            }
        }
        catch (Exception ex)
        {
            slot.LookupStatus = $"Error: {ex.Message}";
        }
        finally
        {
            slot.IsLooking = false;
        }
    }
}

// ── FavoriteSlot (observable — lat/lon fields update the UI live) ──────────

/// <summary>
/// Editable row in the Locations tab.
/// Extends ObservableObject so that when LookupSlotAsync writes
/// LatStr/LonStr, the TextBoxes update immediately without needing
/// a CollectionChanged or manual refresh.
/// </summary>
public class FavoriteSlot : ObservableObject
{
    public int SlotNumber { get; set; }

    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    private string _latStr = string.Empty;
    public string LatStr
    {
        get => _latStr;
        set => SetProperty(ref _latStr, value);
    }

    private string _lonStr = string.Empty;
    public string LonStr
    {
        get => _lonStr;
        set => SetProperty(ref _lonStr, value);
    }

    private bool _isLooking;
    public bool IsLooking
    {
        get => _isLooking;
        set
        {
            SetProperty(ref _isLooking, value);
            OnPropertyChanged(nameof(IsNotLooking));  // drives IsEnabled on the button
        }
    }

    /// <summary>IsLooking negated — bound to the Lookup button's IsEnabled.</summary>
    public bool IsNotLooking => !_isLooking;

    private string _lookupStatus = string.Empty;
    public string LookupStatus
    {
        get => _lookupStatus;
        set
        {
            SetProperty(ref _lookupStatus, value);
            OnPropertyChanged(nameof(HasLookupStatus));
        }
    }

    /// <summary>True when there is status text to show below the row.</summary>
    public bool HasLookupStatus => !string.IsNullOrEmpty(_lookupStatus);
}