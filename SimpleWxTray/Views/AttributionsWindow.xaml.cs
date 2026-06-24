/* ══════════════════════════════════════════════════════════════
   Views/AttributionsWindow.xaml.cs  — NEW FILE
   Content from attributions.json (the version Tate uploaded).
   ══════════════════════════════════════════════════════════════ */
using System.Windows;

namespace SimpleWxTray.Views;

public partial class AttributionsWindow : Window
{
    // Content from attributions.json — embedded to keep app self-contained.
    private static readonly string AttributionText = """
        ── Weather Icons ──
        Oxygen Icons
        Author: Oxygen Team / KDE
        Source: https://github.com/KDE/oxygen-icons
        License: LGPL (https://www.gnu.org/licenses/lgpl-3.0.html)
 
        ── Weather Data ──
        National Weather Service API
        Author: NOAA / NWS
        Source: https://www.weather.gov/documentation/services-web-api
        License: Public Domain
 
        IP Geolocation
        Author: ip-api.com
        Source: http://ip-api.com
        License: Free for non-commercial use
 
        ── Space Weather Data ──
        NOAA Space Weather Prediction Center
        Author: NOAA SWPC
        Source: https://www.swpc.noaa.gov
        License: Public Domain
 
        HamQSL Solar-Terrestrial Data
        Author: N0NBH / HamQSL.com
        Source: https://www.hamqsl.com/solarxml.php
        License: Free for non-commercial use with attribution
        """;

    public AttributionsWindow()
    {
        InitializeComponent();
        ContentBlock.Text = AttributionText;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}