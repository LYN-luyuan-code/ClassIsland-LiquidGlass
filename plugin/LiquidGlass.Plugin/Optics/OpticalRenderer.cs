using System.Buffers;

namespace LiquidGlass.Plugin.Optics;

/// <summary>Only backdrop pixels pass through this renderer. UI content stays sharp.</summary>
public static class OpticalRenderer
{
    private static readonly ParallelOptions Workers=new(){MaxDegreeOfParallelism=Math.Min(4,Environment.ProcessorCount)};
    public static int Padding(GlassSettings p,double scale) => (int)Math.Ceiling((p.Refraction*1.2+p.Blur*3+3)*scale);
    public static byte[] Render(byte[] source,int sourceWidth,int sourceHeight,LensMap lens,int padding,GlassSettings settings,double lightX=.25,double lightY=.1)
    {
        var p=settings.Validated();
        if(sourceWidth<lens.Width+2*padding || sourceHeight<lens.Height+2*padding || source.Length<(long)sourceWidth*sourceHeight*4) throw new ArgumentException("Backdrop does not include the lens and its sample padding.");
        var length=checked(sourceWidth*sourceHeight*4); var blurred=ArrayPool<byte>.Shared.Rent(length); var scratch=ArrayPool<byte>.Shared.Rent(length);
        var opaque=true;for(var i=3;i<length;i+=4)if(source[i]!=255){opaque=false;break;}
        try {
            Array.Copy(source,blurred,length);
            var tintRgb=p.Tint();
            var radius=(int)Math.Round(p.Blur*lens.Scale);
            if(radius>0) for(var pass=0;pass<3;pass++) { Box(blurred,scratch,sourceWidth,sourceHeight,radius,true,opaque?3:4); Box(scratch,blurred,sourceWidth,sourceHeight,radius,false,opaque?3:4); }
            var output=new byte[lens.Width*lens.Height*4]; var alpha=p.Mode=="solid"?1:Math.Pow(1-p.Transparency/100,2);
            var lx=(lightX-.5)*1.4; var ly=(lightY-.5)*1.4; var lz=.8; var ll=Math.Sqrt(lx*lx+ly*ly+lz*lz); lx/=ll; ly/=ll; lz/=ll;
            void Row(int y) { double top=1-(double)y/lens.Height;var rowAlpha=Math.Clamp(alpha+.032*top*top*top,0,1);for(var x=0;x<lens.Width;x++) {
                var i=y*lens.Width+x; var o=i*4; double coverage=lens.Coverage[i]; if(coverage<=0) continue;
                var dx=lens.OffsetX[i]*p.Refraction; var dy=lens.OffsetY[i]*p.Refraction;
                // Subpixel spectral offset is deliberately restricted to lens edges.
                var fringe=p.Dispersion*lens.Weight[i]*lens.Scale*.55;
                var pos=((y+padding)*sourceWidth+x+padding)*4;bool direct=lens.Weight[i]==0;
                double b=direct?blurred[pos]:Sample(blurred,sourceWidth,sourceHeight,x+padding+dx-lens.NormalX[i]*fringe,y+padding+dy-lens.NormalY[i]*fringe,0);
                double g=direct?blurred[pos+1]:Sample(blurred,sourceWidth,sourceHeight,x+padding+dx,y+padding+dy,1);
                double r=direct?blurred[pos+2]:Sample(blurred,sourceWidth,sourceHeight,x+padding+dx+lens.NormalX[i]*fringe,y+padding+dy+lens.NormalY[i]*fringe,2);
                if(!opaque) {
                var ba=Sample(blurred,sourceWidth,sourceHeight,x+padding+dx-lens.NormalX[i]*fringe,y+padding+dy-lens.NormalY[i]*fringe,3);
                var ga=Sample(blurred,sourceWidth,sourceHeight,x+padding+dx,y+padding+dy,3);
                var ra=Sample(blurred,sourceWidth,sourceHeight,x+padding+dx+lens.NormalX[i]*fringe,y+padding+dy+lens.NormalY[i]*fringe,3);
                var valid=Math.Min(ba,Math.Min(ga,ra))/255;
                if(valid<=0)continue;
                b*=255/ba;g*=255/ga;r*=255/ra;coverage*=valid;
                }
                var luminance=r*.2126+g*.7152+b*.0722;
                r=luminance+(r-luminance)*p.Saturation; g=luminance+(g-luminance)*p.Saturation; b=luminance+(b-luminance)*p.Saturation;
                var t=lens.Weight[i]; var cos=Math.Sqrt(Math.Max(0,1-.9025*t*t)); var sin=.95*t;
                var ndotl=Math.Max(0,lens.NormalX[i]*sin*lx+lens.NormalY[i]*sin*ly+cos*lz);
                var fresnel=.04+.96*Math.Pow(1-cos,5);
                var highlight=p.Highlight*(.022+.11*Math.Pow(ndotl,14)+fresnel*(.08+.25*ndotl));
                // Paired specular rim and inner caustic follow the rounded lens normals.
                // Keep this inside the edge band so the text area stays clear.
                if(p.Mode=="glass"&&p.Gloss>0&&t>0) {
                    var facing=lens.NormalX[i]*lx+lens.NormalY[i]*ly;
                    var lit=Math.Max(0,facing);
                    var opposite=Math.Max(0,-facing);
                    // A narrow highlight ribbon extends along the edge rather
                    // than forming isolated hot spots. Its long envelope moves
                    // with the light; distance is in DIP, independent of DPI.
                    var depth=lens.Depth[i];var rim=1/(1+depth*depth/1.44);
                    var u=(x+.5)/lens.Width;var v=(y+.5)/lens.Height;
                    var tangent=(u-lightX)*lens.NormalY[i]-(v-lightY)*lens.NormalX[i];
                    var ribbon=1/(1+tangent*tangent*2.2);
                    var inner=4*t*(1-t);inner*=inner;
                    var reflection=rim*ribbon*(.09+.65*lit+.22*opposite)
                        +inner*(.018+.075*lit*lit);
                    highlight=Math.Clamp(highlight+p.Gloss*reflection,0,.85);
                }
                var gradientAlpha=rowAlpha;
                if(p.Mode=="glass") {
                    var k=((y+padding)*sourceWidth+x+padding)*4;
                    var step=Math.Min(2,padding)*4;var vstep=step*sourceWidth;
                    var delta=0;for(var ch=0;ch<3;ch++)delta=Math.Max(delta,Math.Max(Math.Abs(source[k+ch]-source[k+step+ch]),Math.Abs(source[k+ch]-source[k+vstep+ch])));
                    var detail=Math.Min(1,delta/48.0);var flatGain=.42+.56/(1+lens.Depth[i]*lens.Depth[i]*.08);highlight*=flatGain+(1-flatGain)*detail;
                    if(p.BackgroundColor.Length==0)gradientAlpha*=1-(1-alpha)*(.55+.2*(1-detail));
                }
                var tone=GlassResources.ContrastShift(luminance*(1-gradientAlpha)+(tintRgb.R*.2126+tintRgb.G*.7152+tintRgb.B*.0722)*gradientAlpha,p.Contrast);
                double Finish(double c,double color) {var m=Math.Clamp(c*(1-gradientAlpha)+color*gradientAlpha,0,255);var graded=tone<0?m*(1+tone):m+(255-m)*tone;return graded+(255-graded)*highlight;}
                output[o]=(byte)Math.Round(Finish(b,tintRgb.B)*coverage); output[o+1]=(byte)Math.Round(Finish(g,tintRgb.G)*coverage); output[o+2]=(byte)Math.Round(Finish(r,tintRgb.R)*coverage); output[o+3]=(byte)Math.Round(255*coverage);
            }
            }
            if(lens.Width*lens.Height>=32768)Parallel.For(0,lens.Height,Workers,Row);else for(int y=0;y<lens.Height;y++)Row(y);
            return output;
        } finally { ArrayPool<byte>.Shared.Return(blurred); ArrayPool<byte>.Shared.Return(scratch); }
    }
    private static double Sample(byte[] data,int w,int h,double x,double y,int c)
    {
        x=Math.Clamp(x,0,w-1); y=Math.Clamp(y,0,h-1); var x0=(int)x; var y0=(int)y; var x1=Math.Min(x0+1,w-1); var y1=Math.Min(y0+1,h-1); var tx=x-x0; var ty=y-y0;
        return (data[(y0*w+x0)*4+c]*(1-tx)+data[(y0*w+x1)*4+c]*tx)*(1-ty)+(data[(y1*w+x0)*4+c]*(1-tx)+data[(y1*w+x1)*4+c]*tx)*ty;
    }
    private static void Box(byte[] src,byte[] dst,int w,int h,int radius,bool horizontal,int channels)
    {
        var major=horizontal?w:h; var minor=horizontal?h:w; var divisor=2*radius+1;
        void Line(int line) {
            var stride=horizontal?4:w*4;var start=horizontal?line*w*4:line*4;
            int b=0,g=0,r=0,a=0;for(int j=-radius;j<=radius;j++){int k=start+Math.Clamp(j,0,major-1)*stride;b+=src[k];g+=src[k+1];r+=src[k+2];if(channels==4)a+=src[k+3];}
            for(int j=0,k=start;j<major;j++,k+=stride){int add=start+Math.Min(major-1,j+radius+1)*stride,sub=start+Math.Max(0,j-radius)*stride;
                dst[k]=(byte)(b/divisor);dst[k+1]=(byte)(g/divisor);dst[k+2]=(byte)(r/divisor);
                b+=src[add]-src[sub];g+=src[add+1]-src[sub+1];r+=src[add+2]-src[sub+2];
                if(channels==4){dst[k+3]=(byte)(a/divisor);a+=src[add+3]-src[sub+3];}
            }
        }
        if(w*h>=32768)Parallel.For(0,minor,Workers,Line);else for(int line=0;line<minor;line++)Line(line);
    }
}
