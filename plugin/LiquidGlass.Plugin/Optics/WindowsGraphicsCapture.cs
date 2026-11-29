using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LiquidGlass.Plugin.Optics;

/// <summary>
/// Window-only WGC, called serially by the existing optics worker. Raw ABI keeps
/// the portable net8 plugin free of WinRT projection/runtime dependencies.
/// ABI source: microsoft/windows-rs Windows/Graphics/Capture/mod.rs and Win32/Graphics/Direct3D11.
/// Never captures a display, changes capture exclusion, or suppresses consent/borders.
/// </summary>
public sealed class WindowsGraphicsCapture : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width,Height; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct TextureDesc {
        public uint Width,Height,MipLevels,ArraySize,Format,SampleCount,SampleQuality,Usage,BindFlags,CpuAccessFlags,MiscFlags;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Box {public uint Left,Top,Front,Right,Bottom,Back;}
    [StructLayout(LayoutKind.Sequential)] private struct Mapped {public nint Data;public uint RowPitch,DepthPitch;}
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int OutPtr(nint self,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetSize(nint self,out Size value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreateItem(nint self,nint hwnd,ref Guid iid,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreatePool(nint self,nint device,int format,int count,Size size,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreateSession(nint self,nint item,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetInterface(nint self,ref Guid iid,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ActionHr(nint self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetBool(nint self,byte value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void GetDesc(nint self,out TextureDesc value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreateTexture(nint self,ref TextureDesc desc,nint initial,out nint texture);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void CopyRegion(nint self,nint dst,uint dstSub,uint x,uint y,uint z,nint src,uint srcSub,ref Box box);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Map(nint self,nint resource,uint sub,uint type,uint flags,out Mapped data);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void Unmap(nint self,nint resource,uint sub);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void ActionVoid(nint self);
    [DllImport("combase.dll")] private static extern int RoInitialize(uint type);
    [DllImport("combase.dll")] private static extern void RoUninitialize();
    [DllImport("combase.dll",CharSet=CharSet.Unicode)] private static extern int WindowsCreateString(string text,int length,out nint value);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(nint value);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(nint name,ref Guid iid,out nint factory);
    [DllImport("ole32.dll")] private static extern int CoIncrementMTAUsage(out nint cookie);
    [DllImport("ole32.dll")] private static extern int CoDecrementMTAUsage(nint cookie);
    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(nint adapter,uint driver,nint software,uint flags,nint levels,uint count,uint sdk,out nint device,out uint level,out nint context);
    [DllImport("d3d11.dll")] private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi,out nint device);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd,out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd,uint attribute,out Rect rect,int size);
    private sealed class Session(nint hwnd,uint pid) {
        public nint Hwnd=hwnd,Item,Pool,Capture,Frame;public uint Pid=pid;public Size Size;public long Used;
        public void Close() {CloseObject(ref Frame);CloseObject(ref Capture);CloseObject(ref Pool);Release(ref Item);}
    }
    private readonly Dictionary<nint,Session> _sessions=[];
    private readonly Dictionary<nint,long> _unavailableUntil=[];
    private nint _device,_context,_runtimeDevice,_mtaCookie;
    public string LastCaptureSummary {get;private set;}="";
    public string LastFallbackReason {get;private set;}="";
    private static T V<T>(nint obj,int slot) where T:Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size));
    private static void Check(int hr) {if(hr<0)Marshal.ThrowExceptionForHR(hr);}
    private static nint Query(nint obj,string iid) {var id=new Guid(iid);Check(Marshal.QueryInterface(obj,ref id,out var value));return value;}
    private static void Release(ref nint obj) {var p=obj;obj=0;if(p!=0)Marshal.Release(p);}
    private static void CloseObject(ref nint obj) {
        var p=obj;obj=0;if(p==0)return;
        try {var id=new Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e");if(Marshal.QueryInterface(p,ref id,out var closable)>=0) {
            try {V<ActionHr>(closable,6)(closable);} finally {Release(ref closable);}
        }} finally {Marshal.Release(p);}
    }
    private static nint Factory(string name,string iid) {
        Check(WindowsCreateString(name,name.Length,out var text));
        try {var id=new Guid(iid);Check(RoGetActivationFactory(text,ref id,out var factory));return factory;}
        finally {WindowsDeleteString(text);}
    }
    private void EnsureDevice() {
        if(_device!=0)return;
        if(_mtaCookie==0)Check(CoIncrementMTAUsage(out _mtaCookie));
        var hr=D3D11CreateDevice(0,1,0,0x20,0,0,7,out _device,out _,out _context);
        if(hr<0) {Release(ref _context);Release(ref _device);Check(D3D11CreateDevice(0,5,0,0x20,0,0,7,out _device,out _,out _context));}
        nint dxgi=0,inspectable=0;
        try {dxgi=Query(_device,"54ec77fa-1377-44e6-8c32-88fd5f44c84c");Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out inspectable));_runtimeDevice=Query(inspectable,"a37624ab-8d5f-4650-9d3e-9eae3d9bc670");}
        finally {Release(ref inspectable);Release(ref dxgi);}
    }
    private Session Open(nint hwnd) {
        GetWindowThreadProcessId(hwnd,out var pid);var s=new Session(hwnd,pid);nint factory=0;
        try {
            factory=Factory("Windows.Graphics.Capture.GraphicsCaptureItem","3628e81b-3cac-4c60-b7f4-23ce0e0c3356");
            var iid=new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");Check(V<CreateItem>(factory,3)(factory,hwnd,ref iid,out s.Item));Release(ref factory);
            Check(V<GetSize>(s.Item,7)(s.Item,out s.Size));
            if(s.Size.Width<=0||s.Size.Height<=0||(long)s.Size.Width*s.Size.Height>16_777_216)throw new BackdropUnavailableException("WGC 窗口尺寸不可用或过大");
            while(_sessions.Count>0&&(_sessions.Count>=8||_sessions.Values.Sum(v=>(long)v.Size.Width*v.Size.Height)+(long)s.Size.Width*s.Size.Height>16_777_216)) {
                var oldest=_sessions.Values.MinBy(v=>v.Used)!;oldest.Close();_sessions.Remove(oldest.Hwnd);
            }
            factory=Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool","589b103f-6bbc-5df5-a991-02e28b3b66d5");
            Check(V<CreatePool>(factory,6)(factory,_runtimeDevice,87,2,s.Size,out s.Pool));
            Check(V<CreateSession>(s.Pool,10)(s.Pool,s.Item,out s.Capture));
            // Cursor capture is optional on Win10 2004+. Keep the OS border and consent behavior.
            nint cursor=0;
            try {cursor=Query(s.Capture,"2c39ae40-7d2e-5044-804e-8b6799d4cf9e");Check(V<SetBool>(cursor,7)(cursor,0));}
            catch(COMException) { } finally {Release(ref cursor);}
            Check(V<ActionHr>(s.Capture,6)(s.Capture));return s;
        } catch {s.Close();throw;} finally {Release(ref factory);}
    }
    private static Rect Bounds(nint hwnd,Size size) {
        if(DwmGetWindowAttribute(hwnd,9,out var r,Marshal.SizeOf<Rect>())==0&&r.Right-r.Left==size.Width&&r.Bottom-r.Top==size.Height)return r;
        if(GetWindowRect(hwnd,out r)&&r.Right-r.Left==size.Width&&r.Bottom-r.Top==size.Height)return r;
        throw new BackdropUnavailableException("WGC 窗口位置/尺寸已变化，等待下一帧");
    }
    public byte[] CaptureBehind(nint main,int x,int y,int width,int height) {
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))throw new BackdropUnavailableException("WGC 需要 Windows 10 2004 或更新版本");
        using var dpi=WindowsCapture.PhysicalCoordinates();
        if(main==0||width<=0||height<=0||(long)width*height>2_500_000)throw new ArgumentException("无效的 WGC 采样区域");
        foreach(var old in _sessions.Values.Where(s=>Stopwatch.GetElapsedTime(s.Used).TotalSeconds>2).ToArray()) {old.Close();_sessions.Remove(old.Hwnd);}
        var sx=Math.Max(x,GetSystemMetrics(76));var sy=Math.Max(y,GetSystemMetrics(77));
        var cw=Math.Min(x+width,GetSystemMetrics(76)+GetSystemMetrics(78))-sx;
        var ch=Math.Min(y+height,GetSystemMetrics(77)+GetSystemMetrics(79))-sy;
        if(cw<=0||ch<=0)throw new BackdropUnavailableException("WGC 采样区域不在屏幕内");
        BackdropWindow[] Relevant()=>WindowsCapture.BehindWindows(main).Where(w=>w.Available&&w.Right>sx&&w.Bottom>sy&&w.Left<sx+cw&&w.Top<sy+ch).ToArray();
        var windows=Relevant();var composite=new BackdropComposite(cw,ch);var processed=0;var captured=0;var clock=Stopwatch.StartNew();
        foreach(var window in windows) {
            if(!composite.Needs(0,0,cw,ch))break;
            if(processed>=12)break;processed++;
            var cx=Math.Max(sx,window.Left);var cy=Math.Max(sy,window.Top);
            var ww=Math.Min(sx+cw,window.Right)-cx;var hh=Math.Min(sy+ch,window.Bottom)-cy;
            if(!composite.Needs(cx-sx,cy-sy,ww,hh))continue;
            if(window.OwnProcess||clock.ElapsedMilliseconds>650||(_unavailableUntil.TryGetValue(window.Handle,out var until)&&until>Stopwatch.GetTimestamp())) {
                composite.Block(cx-sx,cy-sy,ww,hh);continue;
            }
            try {
                var plane=CaptureWindow(window.Handle,cx,cy,ww,hh,true,window.Transparent?80:250);
                var hasAlpha=false;for(var i=3;i<plane.Length;i+=4)hasAlpha|=plane[i]!=0;
                if(!hasAlpha&&!window.Transparent)throw new BackdropUnavailableException($"WGC 后方窗口 0x{window.Handle:X} 未提供有效像素");
                composite.Add(plane,ww,hh,cx-sx,cy-sy);captured++;
            } catch(BackdropUnavailableException e) {
                // Do not paint a deeper window through an unknown foreground.
                // Leave only these pixels to the existing static glass layer.
                composite.Block(cx-sx,cy-sy,ww,hh);
                _unavailableUntil[window.Handle]=Stopwatch.GetTimestamp()+Stopwatch.Frequency/(e.Message.Contains("尚未收到")?10:2);
                LastFallbackReason=$"0x{window.Handle:X}: {e.Message}";
            }
        }
        var pixels=composite.FinishWithFallback(out var fallbackPixels);
        if(!windows.Take(processed).SequenceEqual(Relevant().Take(processed)))
            throw new BackdropUnavailableException("WGC 后方窗口层级或位置已变化，丢弃过期图像");
        LastCaptureSummary=(captured>1?$"{captured} 个窗口合成":"窗口捕获")+(fallbackPixels>0?" · 局部静态回退":"");
        if(fallbackPixels==0)LastFallbackReason="";
        return WindowsCapture.Expand(pixels,cw,ch,width,height,sx-x,sy-y);
    }
    // Public for a standalone, window-only native diagnostic. Never accepts our own process.
    public byte[] CaptureWindow(nint hwnd,int x,int y,int width,int height,bool allowTransparent=false,int frameWaitMilliseconds=250) {
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))throw new PlatformNotSupportedException();
        using var dpi=WindowsCapture.PhysicalCoordinates();
        if(width<=0||height<=0||(long)width*height>2_500_000)throw new ArgumentOutOfRangeException(nameof(width));
        GetWindowThreadProcessId(hwnd,out var pid);
        if(pid==0||pid==(uint)Environment.ProcessId||!IsWindowVisible(hwnd)||IsIconic(hwnd))throw new BackdropUnavailableException("WGC 不捕获自身、隐藏或最小化窗口");
        var init=RoInitialize(1);if(init<0&&init!=unchecked((int)0x80010106))Check(init);
        try {
            EnsureDevice();
            foreach(var old in _sessions.Values.Where(s=>s.Hwnd!=hwnd&&Stopwatch.GetElapsedTime(s.Used).TotalSeconds>2).ToArray()) {old.Close();_sessions.Remove(old.Hwnd);}
            if(_sessions.TryGetValue(hwnd,out var s)&&s.Pid!=pid) {s.Close();_sessions.Remove(hwnd);s=null;}
            if(s==null) {_sessions[hwnd]=s=Open(hwnd);}
            s.Used=Stopwatch.GetTimestamp();
            // Poll without sleeping: the free-threaded pool continues producing frames.
            for(var drain=0;drain<2;drain++) {
                Check(V<OutPtr>(s.Pool,7)(s.Pool,out var frame));
                if(frame==0)break;
                CloseObject(ref s.Frame);s.Frame=frame;
            }
            if(s.Frame==0)throw new BackdropUnavailableException($"WGC 窗口 0x{hwnd:X} 尚未收到图像");
            Check(V<GetSize>(s.Frame,8)(s.Frame,out var content));
            if(content.Width!=s.Size.Width||content.Height!=s.Size.Height) {s.Close();_sessions.Remove(hwnd);throw new BackdropUnavailableException("WGC 窗口已调整大小，正在重建捕获");}
            var before=Bounds(hwnd,content);var rx=x-before.Left;var ry=y-before.Top;
            byte[] pixels;
            if(allowTransparent) {
                var cx=Math.Max(x,before.Left);var cy=Math.Max(y,before.Top);
                var cw=Math.Min(x+width,before.Right)-cx;var ch=Math.Min(y+height,before.Bottom)-cy;
                pixels=new byte[width*height*4];
                if(cw>0&&ch>0) {
                    var clipped=ReadRegion(s.Frame,cx-before.Left,cy-before.Top,cw,ch);
                    for(var row=0;row<ch;row++)Array.Copy(clipped,row*cw*4,pixels,((cy-y+row)*width+cx-x)*4,cw*4);
                }
            } else {
                if(rx<0||ry<0||rx+width>content.Width||ry+height>content.Height)throw new BackdropUnavailableException("WGC 图像未完整覆盖玻璃区域");
                pixels=ReadRegion(s.Frame,rx,ry,width,height);
                if(!BackdropPolicy.HasRenderedPixels(pixels))throw new BackdropUnavailableException("WGC 返回黑图或无效背景，暂用静态玻璃");
            }
            if(!IsWindowVisible(hwnd)||IsIconic(hwnd)||!GetWindowRect(hwnd,out _)||!Bounds(hwnd,content).Equals(before))throw new BackdropUnavailableException("WGC 后方窗口已移动，丢弃过期图像");
            return pixels;
        } catch(Exception e) when(e is COMException or UnauthorizedAccessException) {Reset();throw new BackdropUnavailableException($"WGC 调用失败 0x{e.HResult:X8}：{e.Message}");}
        finally {if(init>=0)RoUninitialize();}
    }
    private byte[] ReadRegion(nint frame,int x,int y,int width,int height) {
        nint surface=0,access=0,texture=0,staging=0;
        try {
            Check(V<OutPtr>(frame,6)(frame,out surface));access=Query(surface,"a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
            var iid=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");Check(V<GetInterface>(access,3)(access,ref iid,out texture));
            V<GetDesc>(texture,10)(texture,out var desc);
            if(desc.Format!=87||x+width>desc.Width||y+height>desc.Height)throw new BackdropUnavailableException("WGC 返回不兼容的纹理尺寸/格式");
            var stagingDesc=new TextureDesc {Width=(uint)width,Height=(uint)height,MipLevels=1,ArraySize=1,Format=87,SampleCount=1,Usage=3,CpuAccessFlags=0x20000};
            Check(V<CreateTexture>(_device,5)(_device,ref stagingDesc,0,out staging));
            var box=new Box {Left=(uint)x,Top=(uint)y,Right=(uint)(x+width),Bottom=(uint)(y+height),Back=1};
            V<CopyRegion>(_context,46)(_context,staging,0,0,0,0,texture,0,ref box);V<ActionVoid>(_context,111)(_context);
            var timer=Stopwatch.StartNew();Mapped mapped;
            while(true) {
                var hr=V<Map>(_context,14)(_context,staging,0,1,0x100000,out mapped);
                if(hr!=unchecked((int)0x887A000A)) {Check(hr);break;}
                if(timer.ElapsedMilliseconds>8)throw new BackdropUnavailableException("WGC GPU 读回较慢");Thread.Sleep(1);
            }
            try {
                if(mapped.Data==0||mapped.RowPitch<(uint)width*4)throw new BackdropUnavailableException("WGC 图像缓冲区无效");
                var result=new byte[width*height*4];
                for(var row=0;row<height;row++)Marshal.Copy(mapped.Data+checked((int)(row*mapped.RowPitch)),result,row*width*4,width*4);
                return result;
            } finally {V<Unmap>(_context,15)(_context,staging,0);}
        } finally {Release(ref staging);Release(ref texture);Release(ref access);Release(ref surface);}
    }
    // Call only when the existing worker is idle, or from that worker's finally.
    public void Reset() {
        foreach(var s in _sessions.Values)s.Close();_sessions.Clear();
        _unavailableUntil.Clear();
        Release(ref _runtimeDevice);Release(ref _context);Release(ref _device);
        if(_mtaCookie!=0) {var cookie=_mtaCookie;_mtaCookie=0;CoDecrementMTAUsage(cookie);}
    }
    public void Dispose()=>Reset();
}
