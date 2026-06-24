// ══════════════════════════════════════════════════════════════
// Models/SpaceWeatherData.cs  — REPLACE EXISTING FILE
// ══════════════════════════════════════════════════════════════
namespace SimpleWxTray.Models;

public class SpaceWeatherData
{
    // SWPC Kp
    public double KpIndex { get; set; }
    public string KpStateLabel { get; set; } = "--";
    public string KpColor { get; set; } = "#CCCCCC";

    // SWPC X-Ray
    public string XRayClass { get; set; } = "--";
    public string XRayColor { get; set; } = "#CCCCCC";

    // SWPC Solar Flux (F10.7)
    public int SolarFlux { get; set; }
    public string SfiColor { get; set; } = "#CCCCCC";

    // SWPC Solar Wind
    public string SolarWindSpeed { get; set; } = "--";
    public string SolarWindColor { get; set; } = "#CCCCCC";

    // SWPC Particle flux
    public double ElectronFlux { get; set; }
    public string ElectronDisplay { get; set; } = "--";
    public string ElectronColor { get; set; } = "#CCCCCC";
    public double ProtonFlux { get; set; }
    public string ProtonDisplay { get; set; } = "--";
    public string ProtonColor { get; set; } = "#CCCCCC";

    // Geomagnetic storm scale (derived from Kp)
    public string GeomagneticStorm { get; set; } = "None";

    // Forecast Kp (for aurora equatorial boundary)
    public double ForecastKp { get; set; }

    public DateTime ObservationTime { get; set; }

    public static SpaceWeatherData Placeholder => new()
    {
        KpIndex = 0,
        KpStateLabel = "--",
        XRayClass = "--",
        SolarFlux = 0,
        SolarWindSpeed = "--",
        ElectronDisplay = "--",
        ProtonDisplay = "--"
    };
}