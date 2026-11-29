namespace LiquidGlass.Plugin.Optics;

/// <summary>Front-to-back premultiplied BGRA composition of window-only captures.</summary>
public sealed class BackdropComposite
{
    private readonly int _width,_height;
    private readonly byte[] _pixels;
    private readonly bool[] _blocked;
    public BackdropComposite(int width,int height) {
        if(width<=0||height<=0||(long)width*height>2_500_000)throw new ArgumentOutOfRangeException(nameof(width));
        _width=width;_height=height;_pixels=new byte[width*height*4];_blocked=new bool[width*height];
    }
    public bool Needs(int left,int top,int width,int height) {
        for(var y=Math.Max(0,top);y<Math.Min(_height,top+height);y++)
            for(var x=Math.Max(0,left);x<Math.Min(_width,left+width);x++)
                if(!_blocked[y*_width+x]&&_pixels[(y*_width+x)*4+3]<255)return true;
        return false;
    }
    public void Add(byte[] source,int width,int height,int left,int top) {
        if(width<=0||height<=0||source.Length!=(long)width*height*4)throw new ArgumentException("Invalid window frame.");
        for(var y=Math.Max(0,top);y<Math.Min(_height,top+height);y++)
            for(var x=Math.Max(0,left);x<Math.Min(_width,left+width);x++) {
                var dst=(y*_width+x)*4;var src=((y-top)*width+x-left)*4;
                if(_blocked[y*_width+x])continue;
                var remaining=255-_pixels[dst+3];if(remaining==0)continue;
                var alpha=source[src+3];
                if(source[src]>alpha||source[src+1]>alpha||source[src+2]>alpha)
                    throw new BackdropUnavailableException("窗口返回不兼容的透明像素，暂用静态玻璃");
                for(var channel=0;channel<4;channel++)_pixels[dst+channel]=(byte)Math.Min(255,_pixels[dst+channel]+(source[src+channel]*remaining+127)/255);
            }
    }
    public byte[] Finish() {
        if(Needs(0,0,_width,_height)||_blocked.Any(v=>v))throw new BackdropUnavailableException("后方窗口未提供完整背景（透明区域尚无底层图像）");
        return _pixels;
    }
    public void Block(int left,int top,int width,int height) {
        for(var y=Math.Max(0,top);y<Math.Min(_height,top+height);y++)
            for(var x=Math.Max(0,left);x<Math.Min(_width,left+width);x++)
                if(_pixels[(y*_width+x)*4+3]<255)_blocked[y*_width+x]=true;
    }
    public byte[] FinishWithFallback(out int fallbackPixels) {
        fallbackPixels=0;
        for(var i=0;i<_blocked.Length;i++)if(_blocked[i]||_pixels[i*4+3]<255) {
            fallbackPixels++;Array.Clear(_pixels,i*4,4);
        }
        if(fallbackPixels==_blocked.Length)throw new BackdropUnavailableException("WGC 此区域没有可用背景，暂用静态玻璃");
        return _pixels;
    }
}
