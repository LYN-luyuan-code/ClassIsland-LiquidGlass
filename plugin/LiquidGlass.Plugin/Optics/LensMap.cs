namespace LiquidGlass.Plugin.Optics;

/// <summary>Rounded lens in device pixels; the optical profile is specified in DIP.</summary>
public sealed class LensMap
{
    public int Width { get; }
    public int Height { get; }
    public float[] OffsetX { get; }
    public float[] OffsetY { get; }
    public float[] NormalX { get; }
    public float[] NormalY { get; }
    public float[] Weight { get; }
    public float[] Coverage { get; }
    public float[] Depth { get; }
    public double Scale { get; }
    public double Radius { get; }
    public double EdgeWidth { get; }
    public LensMap(int width, int height, double scale, double radius, double edgeWidth)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 1_500_000 || !double.IsFinite(scale) || scale <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        Width=width; Height=height; Scale=scale; Radius=radius; EdgeWidth=edgeWidth;
        var count=width*height; OffsetX=new float[count]; OffsetY=new float[count]; NormalX=new float[count]; NormalY=new float[count]; Weight=new float[count]; Coverage=new float[count];Depth=new float[count];
        var w=width/scale; var h=height/scale; var r=Math.Clamp(radius,0,Math.Min(w,h)/2); var band=Math.Max(.01,Math.Min(edgeWidth,Math.Min(w,h)*.45));
        double Distance(double x,double y) {
            var qx=Math.Abs(x-w/2)-(w/2-r); var qy=Math.Abs(y-h/2)-(h/2-r);
            return Math.Min(Math.Max(qx,qy),0)+Math.Sqrt(Math.Max(qx,0)*Math.Max(qx,0)+Math.Max(qy,0)*Math.Max(qy,0))-r;
        }
        for(var y=0;y<height;y++) for(var x=0;x<width;x++) {
            var i=y*width+x; var px=(x+.5)/scale; var py=(y+.5)/scale; var d=Distance(px,py);
            Coverage[i]=(float)Math.Clamp(.5-d*scale,0,1);
            Depth[i]=(float)Math.Max(0,-d);
            // C2-continuous shoulder removes a visible crease where the lens
            // joins the flat center, including while its width is animating.
            var t=Math.Clamp(1-Math.Max(0,-d)/band,0,1); t=t*t*t*(t*(t*6-15)+10); Weight[i]=(float)t;
            if(t<=0 || Coverage[i]<=0) continue;
            var qx=Math.Abs(px-w/2)-(w/2-r);var qy=Math.Abs(py-h/2)-(h/2-r);
            var dx=Math.Max(qx,0);var dy=Math.Max(qy,0);var length=Math.Sqrt(dx*dx+dy*dy);
            var nx=length>1e-9?dx/length:qx>=qy?1:0;
            var ny=length>1e-9?dy/length:qx>=qy?0:1;
            nx*=Math.Sign(px-w/2);ny*=Math.Sign(py-h/2);
            // Snell-shaped convex profile: incident angle minus transmitted
            // angle for n=1.5, normalized to a user-controlled maximum shift.
            var incident=Math.Asin(.95*t); var transmitted=Math.Asin(.95*t/1.5);
            var profile=Math.Tan(incident-transmitted)/Math.Tan(Math.Asin(.95)-Math.Asin(.95/1.5));
            NormalX[i]=(float)nx; NormalY[i]=(float)ny;
            OffsetX[i]=(float)(-nx*profile*scale); OffsetY[i]=(float)(-ny*profile*scale);
        }
    }
    public bool Matches(int w,int h,double scale,double radius,double edge) => Width==w&&Height==h&&Math.Abs(Scale-scale)<.001&&Radius==radius&&EdgeWidth==edge;
}
