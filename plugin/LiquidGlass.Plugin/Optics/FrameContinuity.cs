namespace LiquidGlass.Plugin.Optics;

/// <summary>A resize may discard work, but must not blank the last good image.</summary>
public sealed class FrameContinuity
{
    private long? _lastPresented;
    public void Presented(long now) => _lastPresented=now;
    public bool CanHold(long now,long frequency) => _lastPresented is {} last && frequency>0 && now>=last && (double)(now-last)/frequency<=.75;
    public void Clear() => _lastPresented=null;
}
