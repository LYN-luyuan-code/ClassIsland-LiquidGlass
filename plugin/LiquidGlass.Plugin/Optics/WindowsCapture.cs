using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LiquidGlass.Plugin.Optics;

public readonly record struct BackdropWindow(nint Handle,int Left,int Top,int Right,int Bottom,bool Available,bool Transparent,bool OwnProcess,bool Unresponsive=false);

public static class BackdropPolicy
{
    public static byte[] Capture(Func<uint,byte[]?> capture,Func<double> elapsedMilliseconds)
    {
        var full=capture(2); // PW_RENDERFULLCONTENT, also used by Chromium.
        if(full!=null&&HasRenderedPixels(full))return full;
        if(elapsedMilliseconds()>700)throw new BackdropUnavailableException("后方应用完整内容取图较慢");
        var basic=capture(0);
        if(basic!=null&&HasRenderedPixels(basic))return basic;
        throw new BackdropUnavailableException("后方应用在完整内容及普通模式下均未提供有效背景");
    }
    // Candidates are ordered from immediately behind ClassIsland downwards.
    // Never paint through a nearer partial or transparent background window.
    public static BackdropWindow? Select(IEnumerable<BackdropWindow> candidates,int x,int y,int width,int height)
    {
        foreach(var w in candidates) {
            if(!w.Available||w.Right<=x||w.Bottom<=y||w.Left>=x+width||w.Top>=y+height)continue;
            if(w.OwnProcess||w.Transparent||w.Unresponsive||w.Left>x||w.Top>y||w.Right<x+width||w.Bottom<y+height)return null;
            return w;
        }
        return null;
    }
    public static bool HasRenderedPixels(byte[] pixels)
    {
        if(pixels.Length==0||pixels.Length%4!=0)return false;
        var nonBlack=false;var missingRun=0;var threshold=Math.Min(8,pixels.Length/4);
        for(var i=0;i<pixels.Length;i+=4) {
            missingRun=pixels[i]==17&&pixels[i+1]==29&&pixels[i+2]==43?missingRun+1:0;
            if(missingRun>=threshold)return false;
            nonBlack|=pixels[i]!=0||pixels[i+1]!=0||pixels[i+2]!=0;
        }
        return nonBlack;
    }
}

/// <summary>Requests the background window to draw itself. Never excludes ClassIsland from capture.</summary>
public static class WindowsCapture
{
    [StructLayout(LayoutKind.Sequential)] private struct Rect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] private struct Point {public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo {
        public uint Size;public int Width,Height;public ushort Planes,BitCount;public uint Compression,SizeImage;public int XPelsPerMeter,YPelsPerMeter;public uint ClrUsed,ClrImportant,Color;
    }
    [DllImport("user32.dll",SetLastError=true)] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window,nint dc);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window,uint relation);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window,out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window,out uint process);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(nint window,int index);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window,uint attribute,out int value,int size);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool PrintWindow(nint window,nint dc,uint flags);
    [DllImport("gdi32.dll",SetLastError=true)] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll",SetLastError=true)] private static extern nint CreateDIBSection(nint dc,ref BitmapInfo info,uint usage,out nint bits,nint section,uint offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc,nint value);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint value);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern bool SetViewportOrgEx(nint dc,int x,int y,out Point previous);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll",SetLastError=true)] private static extern bool BitBlt(nint destination,int dx,int dy,int width,int height,nint source,int sx,int sy,uint operation);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action,uint parameter,out bool value,uint flags);
    [DllImport("user32.dll",SetLastError=true)] private static extern nint SetThreadDpiAwarenessContext(nint context);
    private sealed class DpiScope : IDisposable {
        private nint _previous;
        public DpiScope() {_previous=SetThreadDpiAwarenessContext(new nint(-4));if(_previous==0)throw new Win32Exception(Marshal.GetLastWin32Error());}
        public void Dispose() {if(_previous!=0) {SetThreadDpiAwarenessContext(_previous);_previous=0;}}
    }
    public static IDisposable PhysicalCoordinates()=>new DpiScope();
    public static bool MotionAllowed=>!OperatingSystem.IsWindows()||!SystemParametersInfo(0x1042,0,out var animated,0)||animated;

    // Explicit opt-in experiment: this captures the composed screen INCLUDING
    // ClassIsland. Never use capture exclusion to suppress the resulting feedback.
    public static byte[] CaptureScreen(int x,int y,int width,int height)
    {
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))throw new PlatformNotSupportedException("屏幕取图需要 Windows 10 2004 或更新版本");
        using var dpi=PhysicalCoordinates();
        if(width<=0||height<=0||width>8192||height>2048||(long)width*height>2_500_000)throw new ArgumentOutOfRangeException(nameof(width));
        var left=GetSystemMetrics(76);var top=GetSystemMetrics(77);
        var sx=Math.Max(x,left);var sy=Math.Max(y,top);
        var cw=Math.Min(x+width,left+GetSystemMetrics(78))-sx;var ch=Math.Min(y+height,top+GetSystemMetrics(79))-sy;
        if(cw<=0||ch<=0)throw new BackdropUnavailableException("玻璃不在可采样屏幕内");
        nint screen=0,dc=0,bitmap=0,old=0;
        try {
            screen=GetDC(0);if(screen==0)throw new Win32Exception(Marshal.GetLastWin32Error());
            dc=CreateCompatibleDC(screen);if(dc==0)throw new Win32Exception(Marshal.GetLastWin32Error());
            var info=new BitmapInfo {Size=40,Width=cw,Height=-ch,Planes=1,BitCount=32};
            bitmap=CreateDIBSection(screen,ref info,0,out var bits,0,0);if(bitmap==0||bits==0)throw new Win32Exception(Marshal.GetLastWin32Error());
            old=SelectObject(dc,bitmap);if(old==0||old==new nint(-1))throw new Win32Exception(Marshal.GetLastWin32Error());
            if(!BitBlt(dc,0,0,cw,ch,screen,sx,sy,0x40CC0020))throw new Win32Exception(Marshal.GetLastWin32Error()); // SRCCOPY | CAPTUREBLT
            GdiFlush();var pixels=new byte[cw*ch*4];Marshal.Copy(bits,pixels,0,pixels.Length);
            for(var i=3;i<pixels.Length;i+=4)pixels[i]=255; // GDI alpha is undefined.
            return Expand(pixels,cw,ch,width,height,sx-x,sy-y);
        } finally {if(old!=0&&old!=new nint(-1)&&dc!=0)SelectObject(dc,old);if(bitmap!=0)DeleteObject(bitmap);if(dc!=0)DeleteDC(dc);if(screen!=0)ReleaseDC(0,screen);}
    }

    public static byte[] Expand(byte[] pixels,int cw,int ch,int width,int height,int dx,int dy)
    {
        if(cw<=0||ch<=0||width<=0||height<=0||dx<0||dy<0||dx+cw>width||dy+ch>height||pixels.Length!=(long)cw*ch*4)
            throw new ArgumentException("Invalid clipped backdrop geometry.");
        if(cw==width&&ch==height)return pixels;
        var result=new byte[width*height*4];
        for(var py=0;py<height;py++)for(var px=0;px<width;px++) {
            var src=(Math.Clamp(py-dy,0,ch-1)*cw+Math.Clamp(px-dx,0,cw-1))*4;var dst=(py*width+px)*4;
            Array.Copy(pixels,src,result,dst,4);
        }
        return result;
    }

    private static IEnumerable<BackdropWindow> Behind(nint main)
    {
        GetWindowThreadProcessId(main,out var mainPid);
        var seen=new HashSet<nint>();var current=GetWindow(main,2);
        for(var i=0;i<256&&current!=0&&seen.Add(current);i++,current=GetWindow(current,2)) {
            if(!GetWindowRect(current,out var r))continue;
            GetWindowThreadProcessId(current,out var pid);
            var available=IsWindowVisible(current)&&!IsIconic(current);
            if(DwmGetWindowAttribute(current,14,out var cloaked,sizeof(int))==0&&cloaked!=0)available=false;
            var style=GetWindowLong(current,-20);
            yield return new BackdropWindow(current,r.Left,r.Top,r.Right,r.Bottom,available,(style&0x80020)!=0,pid==(uint)Environment.ProcessId||pid==mainPid,IsHungAppWindow(current));
        }
    }
    public static BackdropWindow[] BehindWindows(nint main) {using var dpi=PhysicalCoordinates();return Behind(main).ToArray();}
    public static BackdropWindow SelectBehind(nint main,int x,int y,int width,int height)
        => BackdropPolicy.Select(Behind(main),x,y,width,height)??throw new BackdropUnavailableException("后方窗口不适合取图（需单个不透明窗口完整覆盖）");
    public static byte[] CaptureBehind(nint main,int x,int y,int width,int height)
    {
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))throw new PlatformNotSupportedException("光学折射需要 Windows 10 2004 或更新版本");
        using var dpi=PhysicalCoordinates();
        if(main==0)throw new ArgumentException("主界面 HWND 无效",nameof(main));
        if(width<=0||height<=0||width>8192||height>2048||(long)width*height>2_500_000)throw new ArgumentOutOfRangeException(nameof(width));
        var left=GetSystemMetrics(76);var top=GetSystemMetrics(77);var right=left+GetSystemMetrics(78);var bottom=top+GetSystemMetrics(79);
        var sx=Math.Max(x,left);var sy=Math.Max(y,top);var cw=Math.Min(x+width,right)-sx;var ch=Math.Min(y+height,bottom)-sy;
        if(cw<=0||ch<=0)throw new BackdropUnavailableException("玻璃不在可采样屏幕内");
        var target=BackdropPolicy.Select(Behind(main),sx,sy,cw,ch)??throw new BackdropUnavailableException("后方窗口不适合取图");
        var tw=target.Right-target.Left;var th=target.Bottom-target.Top;
        if(tw<=0||th<=0||tw>8192||th>8192||(long)tw*th>16_777_216)throw new BackdropUnavailableException("后方整窗取图尺寸过大");
        nint screen=0,dc=0,bitmap=0,old=0;
        try {
            screen=GetDC(0);if(screen==0)throw new Win32Exception(Marshal.GetLastWin32Error());
            dc=CreateCompatibleDC(screen);if(dc==0)throw new Win32Exception(Marshal.GetLastWin32Error());
            // PW_RENDERFULLCONTENT can disregard a shifted viewport (observed
            // on EasiNote). Capture at the window's native origin, then crop.
            var info=new BitmapInfo {Size=40,Width=tw,Height=-th,Planes=1,BitCount=32};
            bitmap=CreateDIBSection(screen,ref info,0,out var bits,0,0);if(bitmap==0||bits==0)throw new Win32Exception(Marshal.GetLastWin32Error());
            old=SelectObject(dc,bitmap);if(old==0||old==new nint(-1))throw new Win32Exception(Marshal.GetLastWin32Error());
            var cropped=new byte[cw*ch*4];
            var sentinelRow=new byte[tw*4];for(var i=0;i<sentinelRow.Length;i+=4){sentinelRow[i]=17;sentinelRow[i+1]=29;sentinelRow[i+2]=43;}
            // This runs on the single background worker. Keep the HDC alive
            // until PrintWindow returns; a timed-out WM_PRINT could still draw.
            var started=Stopwatch.GetTimestamp();
            byte[]? TryPrint(uint flags) {
                // Reset before each attempt so a partial second draw cannot
                // inherit apparently valid pixels from the first attempt.
                for(var row=0;row<th;row++)Marshal.Copy(sentinelRow,0,bits+row*tw*4,sentinelRow.Length);
                var success=PrintWindow(target.Handle,dc,flags);
                GdiFlush();
                for(var row=0;row<ch;row++)Marshal.Copy(bits+((sy-target.Top+row)*tw+sx-target.Left)*4,cropped,row*cw*4,cw*4);
                return success?cropped:null;
            }
            // Both attempts share the same worker and native resources.
            BackdropPolicy.Capture(TryPrint,()=>Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            for(var i=3;i<cropped.Length;i+=4)cropped[i]=255;
            if(!GetWindowRect(target.Handle,out var current)||current.Left!=target.Left||current.Top!=target.Top||current.Right!=target.Right||current.Bottom!=target.Bottom)
                throw new BackdropUnavailableException("后方窗口已移动，丢弃过期图像");
            return Expand(cropped,cw,ch,width,height,sx-x,sy-y);
        } finally {if(old!=0&&old!=new nint(-1)&&dc!=0)SelectObject(dc,old);if(bitmap!=0)DeleteObject(bitmap);if(dc!=0)DeleteDC(dc);if(screen!=0)ReleaseDC(0,screen);}
    }
}

public sealed class BackdropUnavailableException(string message):Exception(message);
