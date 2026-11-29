using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace LiquidGlass.Plugin.Optics;

public class OpticalSurface : Control, IDisposable
{
    private Bitmap? _bitmap;
    private double _radius;
    public OpticalSurface() { IsHitTestVisible=false; }
    public void SetFrame(byte[] pixels,int width,int height,double scale,double radius=0)
    {
        // Submit an immutable image per frame. The compositor may retain the
        // previous image while the worker produces the next frame; never write
        // into memory that an asynchronous render pass can still be reading.
        var pinned=GCHandle.Alloc(pixels,GCHandleType.Pinned);
        Bitmap next;
        try { next=new Bitmap(PixelFormat.Bgra8888,AlphaFormat.Premul,pinned.AddrOfPinnedObject(),new PixelSize(width,height),new Vector(96*scale,96*scale),width*4); }
        finally { pinned.Free(); }
        var previous=_bitmap; _bitmap=next;_radius=radius; previous?.Dispose();
        InvalidateVisual();
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        // DrawImage's bitmap source rectangle is in physical pixels on the
        // pinned Avalonia 11 backend. Using Bitmap.Size would crop a high-DPI
        // source and stretch its upper-left portion across the surface.
        if(_bitmap!=null) {
            using var clip=context.PushClip(new RoundedRect(new Rect(Bounds.Size),_radius));
            context.DrawImage(_bitmap,new Rect(0,0,_bitmap.PixelSize.Width,_bitmap.PixelSize.Height),new Rect(0,0,Bounds.Width,Bounds.Height));
        }
    }
    public void Dispose() { _bitmap?.Dispose(); _bitmap=null; InvalidateVisual(); }
}
