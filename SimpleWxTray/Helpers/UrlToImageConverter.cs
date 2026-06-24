// ══════════════════════════════════════════════════════════════
// Helpers/UrlToImageConverter.cs  — REPLACE (Phase 4 UI)
//
// DecodePixelWidth: 32 → 72
//
// The previous value of 32 caused WPF to downsample the NWS
// PNG icon to a 32px bitmap immediately on decode, then scale
// it back up to display at 72×72. Result: blurry icons.
// Setting DecodePixelWidth = 72 decodes at the display size,
// keeping the NWS icon sharp at the new dimensions.
// ══════════════════════════════════════════════════════════════
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace SimpleWxTray.Helpers;

[ValueConversion(typeof(string), typeof(BitmapImage))]
public class UrlToImageConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string url || string.IsNullOrWhiteSpace(url))
            return null;
        try
        {
            var bmi = new BitmapImage();
            bmi.BeginInit();
            bmi.UriSource = new Uri(url);
            bmi.DecodePixelWidth = 72;   // matches the 72×72 display size — no upscale blur
            bmi.CacheOption = BitmapCacheOption.OnDemand;
            bmi.EndInit();
            return bmi;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}