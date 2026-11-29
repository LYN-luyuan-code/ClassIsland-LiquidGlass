using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Input;

namespace LiquidGlass.Plugin.Optics;

/// <summary>Deterministic test scene, using exactly the Windows pixel renderer.</summary>
public sealed class OpticalPreview : OpticalSurface
{
    private GlassSettings _settings=new(); private LensMap? _map; private Rect _glass;
    private byte[]? _scene; private int _width,_height;
    private int _kind; private double _x=.5,_y=.5; private Point _grab; private IPointer? _pointer;
    public void SelectScene(int index){_kind=Math.Max(0,index);_scene=null;Build();}
    public OpticalPreview() {
        IsHitTestVisible=true;
        PointerPressed+=(_,e)=>{var pos=e.GetPosition(this);if(_pointer!=null||!_glass.Contains(pos))return;_grab=new Point(pos.X-_glass.X,pos.Y-_glass.Y);_pointer=e.Pointer;e.Pointer.Capture(this);e.Handled=true;};
        PointerMoved+=(_,e)=>{if(_pointer!=e.Pointer)return;var pos=e.GetPosition(this);_x=Math.Clamp((pos.X-_grab.X)/Math.Max(1,Bounds.Width-_glass.Width),0,1);_y=Math.Clamp((pos.Y-_grab.Y)/Math.Max(1,Bounds.Height-_glass.Height),0,1);Build();};
        PointerReleased+=(_,e)=>{if(e.Pointer==_pointer)e.Pointer.Capture(null);};PointerCaptureLost+=(_,_)=>_pointer=null;
        Height=130; PropertyChanged+=(_,e)=>{if(e.Property==BoundsProperty)Build();};
        AttachedToVisualTree+=(_,_)=>Build(); DetachedFromVisualTree+=(_,_)=>Dispose();
    }
    public void Update(GlassSettings settings) { if(_settings==settings&&_scene!=null)return; _settings=settings; Build(); }
    private void Build()
    {
        if(Bounds.Width<100)return;
        const double density=1.5; var w=(int)Math.Ceiling(Bounds.Width*density); var h=(int)Math.Ceiling(Height*density);
        if(_scene==null||_width!=w||_height!=h) {
            _width=w;_height=h;_scene=CreateScene(w,h,_kind);
        }
        var gw=Math.Min(w-12,Math.Max(130,(int)(w*.6)));var gh=Math.Min(h,78);var gx=(int)Math.Round((w-gw)*_x);var gy=(int)Math.Round((h-gh)*_y); var p=_settings.Validated();
        if(_map?.Matches(gw,gh,density,p.Radius,p.LensWidth)!=true)_map=new LensMap(gw,gh,density,p.Radius,p.LensWidth);
        var pad=OpticalRenderer.Padding(p,density);var sw=gw+2*pad;var sh=gh+2*pad;var source=new byte[sw*sh*4];
        for(var y=0;y<sh;y++)for(var x=0;x<sw;x++) {
            var src=(Math.Clamp(y+gy-pad,0,h-1)*w+Math.Clamp(x+gx-pad,0,w-1))*4;var dst=(y*sw+x)*4;
            Array.Copy(_scene,src,source,dst,4);
        }
        var glass=OpticalRenderer.Render(source,sw,sh,_map,pad,p);var composed=(byte[])_scene.Clone();
        for(var y=0;y<gh;y++)for(var x=0;x<gw;x++) {
            var src=(y*gw+x)*4;var dst=((gy+y)*w+gx+x)*4;var a=glass[src+3]/255.0;
            for(var c=0;c<3;c++)composed[dst+c]=(byte)Math.Clamp(glass[src+c]+composed[dst+c]*(1-a),0,255);
        }
        _glass=new Rect(gx/density,gy/density,gw/density,gh/density);SetFrame(composed,w,h,density);
    }
    public static byte[] CreateScene(int width,int height,int kind=0)
    {
        var pixels=new byte[width*height*4];
        if(kind>0){
            int rgb=kind switch {1=>0,2=>0xffffff,3=>0x808080,4=>0x103d30,_=>0xe7e9eb};
            string[] digits={"111101101101111","111101111001111","000010000010000","101101111001001","010110010010111"};
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {int col=x/3%24,row=y/3%10;var ink=kind==5&&col<20&&col%4<3&&row<5&&digits[col/4][row*3+col%4]=='1';var c=ink?0x253440:rgb;int i=(y*width+x)*4;pixels[i]=(byte)c;pixels[i+1]=(byte)(c>>8);pixels[i+2]=(byte)(c>>16);pixels[i+3]=255;}
            return pixels;
        }
        for(var y=0;y<height;y++)for(var x=0;x<width;x++) {
            var u=(double)x/width;var v=(double)y/height;
            var ridge=Math.Clamp(.5+.5*Math.Sin(u*7+v*2),0,1);
            var line=(x+y/2)%56<3?-.16:0;var i=(y*width+x)*4;
            pixels[i]=(byte)Math.Clamp(155+ridge*70+line*255,0,255);
            pixels[i+1]=(byte)Math.Clamp(100+u*75+v*55+line*255,0,255);
            pixels[i+2]=(byte)Math.Clamp(90+(1-u)*110+line*255,0,255);pixels[i+3]=255;
        }
        return pixels;
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if(_glass.Width<=0)return;
        var resources=GlassResources.Parse(_settings);
        context.DrawRectangle(null,new Pen((IBrush)resources["LG.Edge"]!,_settings.Border),new RoundedRect(_glass,_settings.Radius));
        var text=new FormattedText("09:41",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),16,(IBrush)resources["LG.Foreground"]!);
        context.DrawText(text,new Point(_glass.X+18,_glass.Y+(_glass.Height-text.Height)/2));
    }
}
