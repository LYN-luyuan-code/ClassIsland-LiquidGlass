using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LiquidGlass.Plugin.Optics;

/// <summary>One bounded worker; stale frames are dropped rather than queued.</summary>
public sealed class WindowsOpticsService : IDisposable
{
    private sealed class Surface(Border border,OpticalSurface layer) {
        public Border Border {get;}=border; public OpticalSurface Layer {get;}=layer; public LensMap? Map;
        public double LightX=.25,LightY=.1;
        public long RetryAfter;
        public FrameContinuity Continuity {get;}=new();
        public bool Resizing;
    }
    private sealed record Request(Surface Target,LensMap Lens,int X,int Y,int Padding,double Scale,double LightX,double LightY);
    private readonly DispatcherTimer _timer=new();
    private readonly Func<bool> _isActive;
    private readonly List<Surface> _surfaces=[];
    private readonly WindowsGraphicsCapture _wgc=new();
    private readonly CaptureAffinity _affinity=new();
    private Window? _main; private nint _mainHandle; private GlassSettings _settings=new();
    private bool _busy,_motionAllowed,_slowFallbackShown; private int _generation; private long _lastScan,_lastTick,_workStarted,_retryAfter;
    private Point? _pointer;
    public string Status {get;private set;}=OperatingSystem.IsWindows()?"光学折射未启用":"Windows 专用；此电脑不采样桌面";
    public event Action? StatusChanged;
    public WindowsOpticsService(Func<bool>? isActive=null) { _isActive=isActive??(()=>true); _timer.Tick+=(_,_)=>Tick(); }
    private void SetStatus(string status) { if(Status==status)return; Status=status; StatusChanged?.Invoke(); }
    public void Configure(Window? main,GlassSettings settings,bool enabled)
    {
        var p=settings.Validated();var sourceChanged=p.ExperimentalScreenCapture!=_settings.ExperimentalScreenCapture||p.UseWindowsGraphicsCapture!=_settings.UseWindowsGraphicsCapture||p.ExcludeFromCapture!=_settings.ExcludeFromCapture;
        _settings=p; _generation++;
        if(sourceChanged) {foreach(var s in _surfaces) {s.Layer.Dispose();s.Continuity.Clear();s.Resizing=false;s.RetryAfter=0;}if(!_busy)_wgc.Reset();}
        if(!OperatingSystem.IsWindows()) { Stop(); return; }
        if(!enabled||!p.OpticalEnabled||p.Mode!="glass"||!_isActive()) { Stop(); SetStatus(p.Mode!="glass"?"静态模式 · 折射采样已停止":"光学折射未启用"); return; }
        if(main==null) { Stop(); SetStatus("主界面尚未就绪"); return; }
        try {
            if(_main!=main||_mainHandle==0) {
                Stop(); _main=main;
                var handle=main.TryGetPlatformHandle(); if(handle?.Handle is not { } hwnd||hwnd==0) throw new InvalidOperationException("无法取得主界面 HWND");
                _mainHandle=hwnd; _motionAllowed=WindowsCapture.MotionAllowed;
                main.PointerMoved+=PointerMoved; main.PointerExited+=PointerExited;
            }
            _affinity.Update(_mainHandle,p.ExperimentalScreenCapture&&p.ExcludeFromCapture&&!p.UseWindowsGraphicsCapture);
            _timer.Interval=TimeSpan.FromSeconds(1/p.OpticalFps); _lastScan=0; _timer.Start();
            _retryAfter=p.ExperimentalScreenCapture?Stopwatch.GetTimestamp()+Stopwatch.Frequency/10:0;SetStatus(p.UseWindowsGraphicsCapture?"WGC · 正在获取后方窗口":p.ExperimentalScreenCapture?"本机屏幕取图 · 远程可能不可见":"正在获取后方应用背景");
        } catch(Exception e) { Stop(); SetStatus("光学折射回退："+e.Message); }
    }
    private void PointerMoved(object? sender,PointerEventArgs e) { if(_main!=null) _pointer=e.GetPosition(_main); }
    private void PointerExited(object? sender,PointerEventArgs e) => _pointer=null;
    private void Scan()
    {
        if(_main==null)return;
        var borders=_main.GetVisualDescendants().OfType<Border>().Where(b=>(b.Classes.Contains("line-background")||b.Classes.Contains("line-background-frame"))&&(b.Child==null||b.Child is OpticalSurface)).Take(12).ToArray();
        foreach(var removed in _surfaces.Where(s=>!borders.Contains(s.Border)).ToArray()) { if(removed.Border.Child==removed.Layer)removed.Border.Child=null; removed.Layer.Dispose(); _surfaces.Remove(removed); }
        foreach(var b in borders) if(_surfaces.All(s=>s.Border!=b)&&b.Child==null) { var layer=new OpticalSurface(); b.Child=layer; _surfaces.Add(new Surface(b,layer)); }
    }
    private async void Tick()
    {
        if(_main==null)return;
        if(!_isActive()) { Stop(); SetStatus("主题已切换 · 光学采样已停止"); return; }
        foreach(var s in _surfaces)if(s.Resizing&&!s.Continuity.CanHold(Stopwatch.GetTimestamp(),Stopwatch.Frequency)) {
            s.Layer.Dispose();s.Continuity.Clear();s.Resizing=false;
        }
        if(_busy) {
            if(!_slowFallbackShown&&_workStarted!=0&&Stopwatch.GetElapsedTime(_workStarted).TotalMilliseconds>800) {
                _slowFallbackShown=true;
                foreach(var s in _surfaces)s.Layer.Dispose();
                SetStatus("后方应用响应较慢 · 暂用静态玻璃");
            }
            return;
        }
        if(!_main.IsVisible) {_wgc.Reset();return;}
        if(Stopwatch.GetTimestamp()<_retryAfter)return;
        var startedVersion=_generation;
        try {
            var now=Stopwatch.GetTimestamp(); var elapsed=_lastTick==0?16:Stopwatch.GetElapsedTime(_lastTick,now).TotalMilliseconds; _lastTick=now;
            if(_lastScan==0||Stopwatch.GetElapsedTime(_lastScan,now).TotalMilliseconds>400) { Scan(); _lastScan=now; }
            var requests=new List<Request>(); var totalPixels=0;
            foreach(var s in _surfaces) {
                if(now<s.RetryAfter)continue;
                var b=s.Border; var layer=s.Layer;
                if(!b.IsEffectivelyVisible||b.GetVisualAncestors().Any(v=>v.Opacity<.02)||layer.Bounds.Width<2||layer.Bounds.Height<2)continue;
                var a=layer.PointToScreen(default); var z=layer.PointToScreen(new Point(layer.Bounds.Width,layer.Bounds.Height));
                var width=z.X-a.X; var height=z.Y-a.Y;
                if(width<=0||height<=0||(long)width*height>1_500_000) { layer.Dispose(); continue; }
                var scale=(double)width/layer.Bounds.Width;
                // A per-pixel screen snapshot is meaningful only for an
                // axis-aligned, uniformly scaled surface. Preserve fallback otherwise.
                var corner=layer.PointToScreen(new Point(layer.Bounds.Width,0));
                if(Math.Abs(corner.Y-a.Y)>1||Math.Abs((double)height/layer.Bounds.Height-scale)>.03) { layer.Dispose(); continue; }
                var radius=Math.Max(0,_settings.Radius-_settings.Border);
                var targetX=.25; var targetY=.1;
                if(_settings.FollowLight&&_motionAllowed&&_pointer is {} point) {
                    var local=_main.TranslatePoint(point,layer);
                    if(local is {} q&&q.X>=0&&q.Y>=0&&q.X<=layer.Bounds.Width&&q.Y<=layer.Bounds.Height) { targetX=q.X/layer.Bounds.Width; targetY=q.Y/layer.Bounds.Height; }
                }
                var weight=1-Math.Exp(-Math.Clamp(elapsed,0,50)/65);
                s.LightX+=(targetX-s.LightX)*weight; s.LightY+=(targetY-s.LightY)*weight;
                var padding=OpticalRenderer.Padding(_settings,scale); var area=(long)(width+2*padding)*(height+2*padding);
                if(area+totalPixels>1_500_000||requests.Count>=8) { layer.Dispose(); s.Map=null; continue; }
                totalPixels+=(int)area;
                if(s.Map?.Matches(width,height,scale,radius,_settings.LensWidth)!=true) s.Map=new LensMap(width,height,scale,radius,_settings.LensWidth);
                requests.Add(new Request(s,s.Map,a.X,a.Y,padding,scale,s.LightX,s.LightY));
            }
            // Keep the free-threaded pools alive during retry/layout gaps.
            // Resetting here repeatedly destroys pools before their first frame arrives.
            if(requests.Count==0)return;
            _busy=true;_slowFallbackShown=false;_workStarted=Stopwatch.GetTimestamp();var version=_generation;var settings=_settings;var mainHandle=_mainHandle;
            try {
                var frames=await Task.Run(()=> {
                    try {
                    var result=new List<(Request Request,byte[]? Pixels,string? Error)>();
                    foreach(var r in requests) {
                        if(version!=Volatile.Read(ref _generation))return result;
                        if(Stopwatch.GetElapsedTime(_workStarted).TotalMilliseconds>800)
                            throw new BackdropUnavailableException("后方应用取图较慢");
                        var w=r.Lens.Width+2*r.Padding; var h=r.Lens.Height+2*r.Padding;
                        try {
                            var source=settings.UseWindowsGraphicsCapture
                                ? _wgc.CaptureBehind(mainHandle,r.X-r.Padding,r.Y-r.Padding,w,h)
                                : settings.ExperimentalScreenCapture
                                ? WindowsCapture.CaptureScreen(r.X-r.Padding,r.Y-r.Padding,w,h)
                                : WindowsCapture.CaptureBehind(mainHandle,r.X-r.Padding,r.Y-r.Padding,w,h);
                            if(version!=Volatile.Read(ref _generation))return result;
                            result.Add((r,OpticalRenderer.Render(source,w,h,r.Lens,r.Padding,settings,r.LightX,r.LightY),null));
                        } catch(Exception e) when(e is BackdropUnavailableException or System.ComponentModel.Win32Exception) {
                            // A component over an unsupported window must not
                            // discard successful captures for other components.
                            result.Add((r,null,e.Message));
                        }
                    }
                    return result;
                    } finally {if(version!=Volatile.Read(ref _generation)||!settings.UseWindowsGraphicsCapture)_wgc.Reset();}
                });
                if(version!=_generation)return;
                if(!_isActive()) { Stop(); SetStatus("主题已切换 · 光学采样已停止"); return; }
                if(Stopwatch.GetElapsedTime(_workStarted).TotalMilliseconds>800)throw new BackdropUnavailableException("后方应用取图较慢");
                var updated=0;string? failure=null;
                foreach(var (r,pixels,error) in frames) {
                    var layer=r.Target.Layer;
                    if(r.Target.Border.Child!=layer)continue;
                    if(pixels==null) {
                        layer.Dispose();r.Target.Continuity.Clear();r.Target.Resizing=false;r.Target.RetryAfter=Stopwatch.GetTimestamp()+Stopwatch.Frequency/(settings.UseWindowsGraphicsCapture?10:1);
                        failure=error;continue;
                    }
                    var origin=layer.PointToScreen(default);
                    var corner=layer.PointToScreen(new Point(layer.Bounds.Width,layer.Bounds.Height));
                    if(!layer.IsEffectivelyVisible||layer.GetVisualAncestors().Any(v=>v.Opacity<.02)) {layer.Dispose();r.Target.Continuity.Clear();continue;}
                    if(origin.X!=r.X||origin.Y!=r.Y||corner.X-origin.X!=r.Lens.Width||corner.Y-origin.Y!=r.Lens.Height) {
                        r.Target.Resizing=true;
                        if(!r.Target.Continuity.CanHold(Stopwatch.GetTimestamp(),Stopwatch.Frequency)) {layer.Dispose();r.Target.Continuity.Clear();}
                        continue;
                    }
                    layer.SetFrame(pixels,r.Lens.Width,r.Lens.Height,r.Scale,r.Lens.Radius);
                    r.Target.Continuity.Presented(Stopwatch.GetTimestamp());r.Target.Resizing=false;
                    r.Target.RetryAfter=0;updated++;
                }
                var fallback=_surfaces.Count(s=>s.RetryAfter>Stopwatch.GetTimestamp());
                SetStatus((settings.UseWindowsGraphicsCapture?"WGC · ":settings.ExperimentalScreenCapture?"本机截图 · ":"")+(fallback>0
                    ? updated>0?$"光学背景已更新 · {fallback} 个区域静态回退": "静态回退："+(failure??"后方背景暂不可用")
                    : settings.UseWindowsGraphicsCapture?"光学背景已更新 · "+_wgc.LastCaptureSummary:"光学背景已更新"));
            } finally {
                _busy=false;
                // Stop/configure may run after the worker's final generation
                // check but before this UI continuation. Close that last race.
                if(version!=_generation||!settings.UseWindowsGraphicsCapture)_wgc.Reset();
            }
        } catch(Exception e) { _busy=false; if(startedVersion==_generation) {
            foreach(var s in _surfaces)s.Layer.Dispose();
            _retryAfter=Stopwatch.GetTimestamp()+Stopwatch.Frequency;
            SetStatus("静态回退："+e.Message);
        } }
    }
    public void Stop()
    {
        _generation++; _timer.Stop();
        try {_affinity.Dispose();}catch(System.ComponentModel.Win32Exception e){SetStatus("捕获排除恢复失败："+e.Message);}
        if(!_busy)_wgc.Reset();
        foreach(var s in _surfaces) { if(s.Border.Child==s.Layer)s.Border.Child=null; s.Layer.Dispose(); }
        _surfaces.Clear();
        if(_main!=null) { _main.PointerMoved-=PointerMoved; _main.PointerExited-=PointerExited; }
        _mainHandle=0;_main=null;_pointer=null;_lastScan=0;_lastTick=0;_retryAfter=0;
    }
    public void Dispose()=>Stop();
}
