using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LiquidGlass.Plugin;

public static class GlassResources
{
    private static readonly string Template = ReadTemplate();
    private static string ReadTemplate()
    {
        using var stream = typeof(GlassResources).Assembly.GetManifestResourceStream("LiquidGlass.Plugin.Theme.template")!;
        using var reader = new StreamReader(stream); return reader.ReadToEnd();
    }
    private static string N(double x) => x.ToString("0.####", CultureInfo.InvariantCulture);
    private static int Round(double n) => (int)Math.Floor(n + .5);
    private static string Color(double tone, double alpha = 1) => $"#{Round(Math.Clamp(alpha, 0, 1) * 255):X2}{Round(tone):X2}{Round(tone):X2}{Round(tone):X2}";
    internal static double ContrastShift(double l,double c) {var v=Math.Clamp(l/255,0,1);return (c-1)*(2*v-1)*v*(1-v)*1.5;}
    private static Dictionary<string,string> Values(GlassSettings input)
    {
        var p = input.Validated(); var alpha = p.Mode == "solid" ? 1 : Math.Pow(1-p.Transparency/100, 2);
        var tone = p.Dark ? Round(22+p.Gray*.36) : Round(255-p.Gray*.85);
        var tint=p.Tint();
        var shift=ContrastShift(.2126*tint.R+.7152*tint.G+.0722*tint.B,p.Contrast);
        double C(double c,double lift)=>Math.Clamp((shift<0?c*(1+shift):c+(255-c)*shift)+lift,0,255);
        string Tint(double a,double lift=0)=>$"#{Round(Math.Clamp(a,0,1)*255):X2}{Round(C(tint.R,lift)):X2}{Round(C(tint.G,lift)):X2}{Round(C(tint.B,lift)):X2}";
        var values = new Dictionary<string, string> {
            ["foreground"] = p.Dark ? "#FFF2F5F8" : "#FF14242E", ["secondary"] = p.Dark ? "#FFCFD9E1" : "#FF42535F",
            ["bright"] = Color(Math.Min(255,tone+14),alpha+.08+p.Highlight*.12), ["base"] = Color(tone,alpha), ["bottom"] = Color(tone,alpha+.04),
            ["edge1"] = Color(255,p.Edge*.65), ["edge2"] = Color(255,p.Edge*.12), ["edge3"] = Color(255,p.Edge*.42),
            ["shadow"] = $"0 4 10 0 {Color(0,p.Shadow)}", ["radius"] = N(p.Radius), ["border"] = N(p.Border)
        };
        if(p.ForegroundColor.Length==7) {values["foreground"]="#FF"+p.ForegroundColor[1..];values["secondary"]="#FF"+p.ForegroundColor[1..];}
        else if(p.BackgroundColor.Length==7) {
            var light=tint.R*.2126+tint.G*.7152+tint.B*.0722>140;
            values["foreground"]=light?"#FF14242E":"#FFF2F5F8";values["secondary"]=light?"#FF42535F":"#FFCFD9E1";
        }
        var gloss=p.Mode=="glass"?p.Gloss:0;
        values["bright"]=Tint(alpha+.08+p.Highlight*.12+gloss*.09,14+gloss*10);values["base"]=Tint(alpha);values["bottom"]=Tint(alpha+.04+gloss*.025);
        values["edge1"]=Color(255,p.Edge*.65+gloss*.23);
        values["edge2"]=Color(255,p.Edge*.12+gloss*.025);
        values["edge3"]=Color(255,p.Edge*.42+gloss*.15);
        return values;
    }
    public static string Generate(GlassSettings input)
    {
        var result = Template; foreach (var (key,value) in Values(input)) result = result.Replace("{{"+key+"}}",value);
        return result;
    }
    public static ResourceDictionary Parse(GlassSettings p)
    {
        // Parse only our material values; never recreate the Fluent template while dragging.
        p = p.Validated(); var v = Values(p);
        LinearGradientBrush Gradient(params (double Offset, string Color)[] stops) {
            var brush = new LinearGradientBrush { StartPoint = new RelativePoint(0,0,RelativeUnit.Relative), EndPoint = new RelativePoint(1,1,RelativeUnit.Relative) };
            foreach (var stop in stops) brush.GradientStops.Add(new GradientStop(Avalonia.Media.Color.Parse(stop.Color),stop.Offset));
            return brush;
        }
        return new ResourceDictionary {
            ["LG.Foreground"] = new SolidColorBrush(Avalonia.Media.Color.Parse(v["foreground"])),
            ["LG.Secondary"] = new SolidColorBrush(Avalonia.Media.Color.Parse(v["secondary"])),
            ["LG.Background"] = Gradient((0,v["bright"]),(.48,v["base"]),(1,v["bottom"])),
            ["LG.Edge"] = Gradient((0,v["edge1"]),(.24,v["edge1"]),(.52,v["edge2"]),(.82,v["edge3"]),(1,v["edge3"])),
            ["LG.CornerRadius"] = new CornerRadius(p.Radius), ["LG.Radius"] = p.Radius,
            ["LG.Border"] = new Thickness(p.Border), ["LG.Shadow"] = BoxShadows.Parse(v["shadow"])
        };
    }
}
