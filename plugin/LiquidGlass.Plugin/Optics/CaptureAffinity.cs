using System.ComponentModel;
using System.Runtime.InteropServices;
namespace LiquidGlass.Plugin.Optics;

/// <summary>Explicit local-only screenshot mode. Restores only the affinity this instance changed.</summary>
public sealed class CaptureAffinity : IDisposable
{
    [DllImport("user32.dll",SetLastError=true)] private static extern bool GetWindowDisplayAffinity(nint window,out uint affinity);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetWindowDisplayAffinity(nint window,uint affinity);
    private nint _window;private uint _previous;
    public void Update(nint window,bool enabled) {
        if(!enabled||window!=_window)Dispose();
        if(!enabled||_window!=0)return;
        if(!GetWindowDisplayAffinity(window,out var previous))throw new Win32Exception(Marshal.GetLastWin32Error());
        if(previous==0x11)return;
        if(!SetWindowDisplayAffinity(window,0x11))throw new Win32Exception(Marshal.GetLastWin32Error());
        _window=window;_previous=previous;
    }
    public void Dispose() {
        if(_window==0)return;
        if(GetWindowDisplayAffinity(_window,out var current)&&current==0x11&&!SetWindowDisplayAffinity(_window,_previous))throw new Win32Exception(Marshal.GetLastWin32Error());
        _window=0;
    }
}
