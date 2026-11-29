using System.Text.Json;
using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;
using LiquidGlass.Plugin.Optics;

namespace LiquidGlass.Plugin;

public sealed class GlassController
{
    public const string ThemeId = "luyuan.liquidglass.portable";
    private readonly string _settingsPath, _themeFolder, _previousPath;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private IXamlThemeService? _themes;
    private string[]? _previous;
    private GlassSettings _saved;
    private Window? _window;
    private readonly WindowsOpticsService _optics;
    private IXamlThemeService? _observedThemes;
    private bool _themeRefreshQueued;
    private bool _shuttingDown;
    private string? _previewError;
    public bool CanUseOptics => OperatingSystem.IsWindowsVersionAtLeast(10,0,19041);
    public string OpticalStatus => $"v{typeof(GlassController).Assembly.GetName().Version?.ToString(3)} · {_optics.Status}";
    public GlassSettings Settings { get; private set; }
    public string Status { get; private set; } = "正在连接主题服务…";
    public bool Enabled => _themes?.EnabledThemes.Contains(ThemeId) == true;
    public event Action? Changed;
    public void OpenWindow()
    {
        if (_window != null) { _window.Show(); _window.Activate(); return; }
        var title = new TextBlock { Text = "Liquid Glass", FontSize = 20, FontWeight = Avalonia.Media.FontWeight.SemiBold, Margin = new Avalonia.Thickness(0,0,0,12) };
        var panel = new DockPanel { Margin = new Avalonia.Thickness(28) };
        DockPanel.SetDock(title, Avalonia.Controls.Dock.Top); panel.Children.Add(title);
        panel.Children.Add(new GlassSettingsPage(this, true));
        _window = new Window { Title = "Liquid Glass 设置", Width = 580, Height = 780, MinWidth = 400, MinHeight = 480, Content = panel, Topmost=Settings.KeepSettingsOnTop };
        _window.Closed += (_, _) => { Flush(); _window = null; };
        _window.Show(); _window.Activate();
    }
    public void CloseWindow() => _window?.Close();

    public GlassController(string configFolder)
    {
        _optics=new WindowsOpticsService(()=>!_shuttingDown&&_themes?.EnabledThemes.LastOrDefault()==ThemeId);
        Directory.CreateDirectory(configFolder);
        _settingsPath = Path.Combine(configFolder, "settings.json");
        _previousPath = Path.Combine(configFolder, "previous-themes.json");
        _themeFolder = Path.GetFullPath(Path.Combine(configFolder, "..", "..", "Themes", ThemeId));
        Directory.CreateDirectory(_themeFolder);
        Settings = ReadSettings(); _saved = Settings;
        _optics.StatusChanged+=()=>Changed?.Invoke();
        try { if (File.Exists(_previousPath)) _previous = JsonSerializer.Deserialize<string[]>(File.ReadAllText(_previousPath)); } catch { /* Optional rollback list; keep normal app startup usable. */ }
        // Install before the app builds the main window. Dynamic defaults also
        // keep the last saved appearance usable when this plugin is disabled.
        AtomicWrite(Path.Combine(_themeFolder, "Styles.axaml"), GlassResources.Generate(Settings));
        AtomicWrite(Path.Combine(_themeFolder, "manifest.yml"), "id: " + ThemeId + "\nname: Liquid Glass · Fluent\nauthor: luyuan\nversion: 1.5.4.0\ndescription: 远程可见优先的玻璃材质，适配 2.1.0.1。\nverticalSafeAreaPx: 12\n");
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Flush(); };
    }
    private GlassSettings ReadSettings()
    {
        var source = File.Exists(_settingsPath) ? _settingsPath : Path.Combine(_themeFolder, "settings.json");
        try { return File.Exists(source) ? (JsonSerializer.Deserialize<GlassSettings>(File.ReadAllText(source), GlassSettings.Json) ?? new()).Validated() : new(); }
        catch { Status = "参数文件无法读取，已载入默认值。"; return new(); }
    }
    public void Connect()
    {
        try {
            _themes = IAppHost.GetService<IXamlThemeService>();
            if(_observedThemes!=_themes) {
                if(_observedThemes!=null)_observedThemes.EnabledThemes.CollectionChanged-=ThemeListChanged;
                _themes.EnabledThemes.CollectionChanged+=ThemeListChanged;_observedThemes=_themes;
            }
            ApplyLive();_previewError=null; Status = Enabled ? "已启用 · 调整即时生效，自动保存" : "主题未启用，点击上方开关开始使用";
        }
        catch (Exception e) { Status = "无法连接主题服务：" + e.Message; }
        Changed?.Invoke();
    }
    private void ThemeListChanged(object? sender,NotifyCollectionChangedEventArgs args)
    {
        if(_shuttingDown)return;
        if(_themes?.EnabledThemes.LastOrDefault()!=ThemeId)_optics.Configure(MainWindow(),Settings,false);
        if(_themeRefreshQueued)return;_themeRefreshQueued=true;
        // Host theme-page changes reload styles after updating the enabled list.
        // Refresh only resources after that event has completed.
        Dispatcher.UIThread.Post(()=> {
            _themeRefreshQueued=false;
            if(_shuttingDown)return;
            try {ApplyLive();} catch {_optics.Configure(MainWindow(),Settings,false);}
            Changed?.Invoke();
        },DispatcherPriority.Background);
    }
    public void SetEnabled(bool enabled)
    {
        string[]? before = null;
        try {
            _themes ??= IAppHost.GetService<IXamlThemeService>();
            if (enabled == Enabled) return;
            before = _themes.EnabledThemes.ToArray();
            if (enabled) {
                _previous = _themes.EnabledThemes.Where(x => x != ThemeId).ToArray();
                if (_previous.Length == 0) _previous = ["classisland.fluent"];
                AtomicWrite(_previousPath, JsonSerializer.Serialize(_previous));
                _themes.EnabledThemes.Clear(); _themes.EnabledThemes.Add(ThemeId);
            } else {
                _themes.EnabledThemes.Clear(); foreach (var id in _previous is { Length: > 0 } ? _previous : ["classisland.fluent"]) _themes.EnabledThemes.Add(id);
            }
            _themes.LoadAllThemes(); ApplyLive();
            var theme = _themes.Themes.FirstOrDefault(x => x.Manifest.Id == ThemeId);
            if (enabled && theme?.IsError == true) throw new InvalidOperationException(theme.Error?.Message ?? "主题加载失败");
            Status = enabled ? "已启用 · 调整即时生效，自动保存" : "已切回原主题";
        } catch (Exception e) {
            Status = "切换主题失败：" + e.Message;
            if (before != null && _themes != null) try { _themes.EnabledThemes.Clear(); foreach (var id in before) _themes.EnabledThemes.Add(id); _themes.LoadAllThemes(); } catch { Status += "；请在主题页切回 Fluent"; }
        }
        Changed?.Invoke();
    }
    public void Update(GlassSettings settings)
    {
        Settings=settings.Validated();
        if(_window!=null)_window.Topmost=Settings.KeepSettingsOnTop;
        _saveTimer.Stop();_saveTimer.Start();
        try {
            ApplyLive();_previewError=null;
            Status = Enabled ? "已预览 · 正在自动保存…" : "主题未启用 · 参数仍会保存";
        } catch (Exception e) { _previewError="预览失败："+e.Message;Status=_previewError;_optics.Configure(MainWindow(),Settings,false); }
        Changed?.Invoke();
    }
    private void ApplyLive()
    {
        if (!Enabled) { _optics.Configure(MainWindow(),Settings,false); return; }
        var main = MainWindow();
        var host = main?.FindControl<Border>("ResourceLoaderBorder");
        if (host == null) throw new InvalidOperationException("主界面资源容器尚未就绪，请重新进入本页");
        var values = GlassResources.Parse(Settings);
        var found = false;
        foreach (var style in Walk(host.Styles)) {
            if (!style.Resources.ContainsKey("LG.Foreground")) continue;
            foreach (var value in values) style.Resources[value.Key] = value.Value;
            found = true;
        }
        if (!found) throw new InvalidOperationException("当前主题不是插件参数版，请关闭再开启主题开关");
        _optics.Configure(main,Settings,true);
    }
    private static Window? MainWindow() => (AppBase.Current.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows.FirstOrDefault(x => x.GetType().Name == "MainWindow");
    private static IEnumerable<Styles> Walk(IEnumerable<IStyle> source)
    {
        foreach (var item in source) {
            if (item is Styles styles) { yield return styles; foreach (var child in Walk(styles)) yield return child; }
            else if (item is StyleInclude include && include.Loaded is Styles included) { yield return included; foreach (var child in Walk(included)) yield return child; }
        }
    }
    public void Flush()
    {
        _saveTimer.Stop();
        try {
            AtomicWrite(_settingsPath, JsonSerializer.Serialize(Settings, GlassSettings.Json));
            AtomicWrite(Path.Combine(_themeFolder, "settings.json"), JsonSerializer.Serialize(Settings, GlassSettings.Json));
            AtomicWrite(Path.Combine(_themeFolder, "Styles.axaml"), GlassResources.Generate(Settings));
            _saved = Settings; Status = _previewError!=null?"参数已保存 · "+_previewError:Enabled ? "已启用 · 参数已自动保存" : "参数已自动保存";
        } catch (Exception e) { Status = "保存失败，请检查文件权限：" + e.Message; }
        Changed?.Invoke();
    }
    public void RestoreDefaults() => Update(new GlassSettings {KeepSettingsOnTop=Settings.KeepSettingsOnTop});
    public void ApplyApplePreset() => Update(GlassSettings.ApplePreset(CanUseOptics) with {
        KeepSettingsOnTop=Settings.KeepSettingsOnTop,
        UseWindowsGraphicsCapture=Settings.UseWindowsGraphicsCapture,
        ExperimentalScreenCapture=Settings.ExperimentalScreenCapture,
        ExcludeFromCapture=Settings.ExcludeFromCapture
    });
    public void Shutdown() { _shuttingDown=true; if(_observedThemes!=null)_observedThemes.EnabledThemes.CollectionChanged-=ThemeListChanged; _optics.Dispose(); Flush(); }
    public void Revert() => Update(_saved);
    private static void AtomicWrite(string path, string content)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, content); File.Move(temp, path, true);
    }
}
