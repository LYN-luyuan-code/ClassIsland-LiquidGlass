using System.Text.Json;

namespace LiquidGlass.Plugin;

public sealed record GlassSettings
{
    public double Transparency { get; init; } = 35;
    public double Gray { get; init; } = 35;
    public double Highlight { get; init; } = .55;
    public double Gloss { get; init; } = .65;
    public double Edge { get; init; } = .65;
    public double Border { get; init; } = 1;
    public double Shadow { get; init; } = .16;
    public double Radius { get; init; } = 20;
    public bool Dark { get; init; }
    public string Mode { get; init; } = "glass";
    public bool OpticalEnabled { get; init; }
    public bool ExperimentalScreenCapture { get; init; }
    public bool UseWindowsGraphicsCapture { get; init; } = true;
    public bool ExcludeFromCapture { get; init; } = true;
    public string ForegroundColor { get; init; } = "";
    public string BackgroundColor { get; init; } = "";
    public double Contrast { get; init; } = 1;
    public double Refraction { get; init; } = 5;
    public double LensWidth { get; init; } = 10;
    public double Blur { get; init; } = 2;
    public double Dispersion { get; init; } = .12;
    public double Saturation { get; init; } = 1.12;
    public double OpticalFps { get; init; } = 24;
    public bool FollowLight { get; init; } = true;
    public bool KeepSettingsOnTop { get; init; } = true;
    public static GlassSettings ApplePreset(bool enableOptics) => new() { Transparency = 68, Gray = 18, Highlight = .6, Gloss = .9, Edge = .7, Border = .75, Shadow = .13, Radius = 20, LensWidth = 12, Refraction = 5.5, Dispersion = .08, OpticalEnabled = enableOptics };

    public GlassSettings Validated() => this with {
        ForegroundColor = NormalizeColor(ForegroundColor), BackgroundColor = NormalizeColor(BackgroundColor), Contrast=Clamp(Contrast,.5,2,1),
        ExperimentalScreenCapture = !UseWindowsGraphicsCapture && ExperimentalScreenCapture,
        Transparency = Clamp(Transparency, 0, 90, 35), Gray = Clamp(Gray, 0, 100, 35),
        Highlight = Clamp(Highlight, 0, 1.5, .55), Edge = Clamp(Edge, 0, 1.5, .65),
        Gloss = Clamp(Gloss, 0, 1.5, .65),
        Border = Clamp(Border, 0, 2, 1), Shadow = Clamp(Shadow, 0, .5, .16),
        Radius = Clamp(Radius, 0, 36, 20), Mode = Mode is "solid" or "low" ? Mode : "glass",
        Refraction = Clamp(Refraction,0,12,5), LensWidth = Clamp(LensWidth,2,24,10), Blur = Clamp(Blur,0,12,2),
        Dispersion = Clamp(Dispersion,0,1,.12), Saturation = Clamp(Saturation,0,2,1.12), OpticalFps = Math.Round(Clamp(OpticalFps,10,60,24))
    };
    private static double Clamp(double v, double min, double max, double fallback) => double.IsFinite(v) ? Math.Clamp(v, min, max) : fallback;
    private static string NormalizeColor(string? value) => value is {Length:7}&&value[0]=='#'&&value[1..].All(Uri.IsHexDigit)?value.ToUpperInvariant():"";
    public (byte R,byte G,byte B) Tint() {
        var p=Validated();if(p.BackgroundColor.Length==7)return (Convert.ToByte(p.BackgroundColor.Substring(1,2),16),Convert.ToByte(p.BackgroundColor.Substring(3,2),16),Convert.ToByte(p.BackgroundColor.Substring(5,2),16));
        var tone=(byte)Math.Clamp(Math.Floor((p.Dark?22+p.Gray*.36:255-p.Gray*.85)+.5),0,255);return(tone,tone,tone);
    }
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
}
