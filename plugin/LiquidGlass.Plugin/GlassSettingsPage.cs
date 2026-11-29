using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Shared;
using LiquidGlass.Plugin.Optics;

namespace LiquidGlass.Plugin;

[SettingsPageInfo("luyuan.liquidglass.settings", "Liquid Glass")]
public sealed class GlassSettingsPage : SettingsPageBase
{
    private readonly GlassController _controller;
    private readonly TextBlock _status=new() {FontSize=12,TextWrapping=TextWrapping.Wrap,MaxLines=2};
    private readonly TextBlock _opticsStatus=new() {FontSize=11,Opacity=.7,TextWrapping=TextWrapping.Wrap,MaxLines=2};
    private readonly ToggleSwitch _enabled=new() {Content="启用主题"};
    private readonly ToggleSwitch _optical=new() {Content="光学折射"};
    private readonly ToggleSwitch _dark=new() {Content="深色玻璃"};
    private readonly ToggleSwitch _solid=new() {Content="不透明背景"};
    private readonly ToggleSwitch _followLight=new() {Content="高光跟随指针"};
    private readonly CheckBox _pin=new() {Content="窗口置顶",FontSize=12};
    private readonly OpticalPreview _preview=new() {Height=112};
    private readonly Dictionary<string,(Slider Slider,TextBlock Value)> _sliders=[];
    private readonly ComboBox _captureMode=new() {ItemsSource=new[]{"WGC 窗口合成","兼容窗口取图","本机截图（可排除自身）"},HorizontalAlignment=HorizontalAlignment.Stretch};
    private readonly ToggleSwitch _exclude=new() {Content="截图时排除 CI 自身（远程不可见）"};
    private readonly Dictionary<string,TextBox> _colors=[];
    private readonly Button _importPreset=new() {Content="导入预设",Margin=new Thickness(0,0,10,0)};
    private readonly Button _exportPreset=new() {Content="导出预设"};
    private readonly TextBlock _presetStatus=new() {FontSize=12,TextWrapping=TextWrapping.Wrap};
    private bool _sync;
    public GlassSettingsPage():this(IAppHost.GetService<GlassController>()) { }
    public GlassSettingsPage(GlassController controller,bool standalone=false)
    {
        _controller=controller;
        var root=new Grid {RowDefinitions=new RowDefinitions("Auto,*,Auto")};
        var header=new StackPanel {Spacing=6,Margin=new Thickness(0,0,0,12)};
        header.Children.Add(_preview);
        var caption=new DockPanel();
        if(standalone) {DockPanel.SetDock(_pin,Dock.Right);caption.Children.Add(_pin);}
        var scenes=new ComboBox {ItemsSource=new[]{"彩色纹理","纯黑","纯白","中灰","深绿","文字"},SelectedIndex=0,MinWidth=90};
        scenes.SelectionChanged+=(_,_)=>_preview.SelectScene(scenes.SelectedIndex);
        DockPanel.SetDock(scenes,Dock.Left);caption.Children.Add(scenes);
        caption.Children.Add(new TextBlock {Margin=new Thickness(8,0),Text="拖动玻璃查看折射",FontSize=12,Opacity=.65,VerticalAlignment=VerticalAlignment.Center});
        header.Children.Add(caption);root.Children.Add(header);

        var body=new StackPanel {Spacing=12,Margin=new Thickness(0,0,12,12)};
        var switches=new Grid {ColumnDefinitions=new ColumnDefinitions("*,*")};
        switches.Children.Add(_enabled);Grid.SetColumn(_optical,1);switches.Children.Add(_optical);body.Children.Add(switches);
        var presets=new WrapPanel {Orientation=Orientation.Horizontal};
        var apple=new Button {Content="Apple 清透",Margin=new Thickness(0,0,10,0)};apple.Click+=(_,_)=>_controller.ApplyApplePreset();presets.Children.Add(apple);
        var reset=new Button {Content="恢复默认"};reset.Click+=(_,_)=>_controller.RestoreDefaults();presets.Children.Add(reset);body.Children.Add(presets);
        var readable=new Button {Content="文字清晰",Margin=new Thickness(10,0,0,0)};
        readable.Click+=(_,_)=>_controller.Update(_controller.Settings with {Transparency=35,Blur=3,Refraction=2,Dispersion=0,Highlight=.25,Gloss=.3,Contrast=1});presets.Children.Add(readable);
        var files=new WrapPanel();files.Children.Add(_importPreset);files.Children.Add(_exportPreset);body.Children.Add(files);
        body.Children.Add(_presetStatus);
        ToolTip.SetTip(_importPreset,"导入 JSON 预设或旧版 settings.json，即时应用并自动保存");
        ToolTip.SetTip(_exportPreset,"保存当前全部玻璃参数为 JSON 文件");
        _importPreset.Click+=async(_,_)=>await TransferPreset(false);
        _exportPreset.Click+=async(_,_)=>await TransferPreset(true);
        body.Children.Add(new TextBlock {Text="渲染方式",FontWeight=Avalonia.Media.FontWeight.SemiBold});body.Children.Add(_captureMode);body.Children.Add(_exclude);
        body.Children.Add(new TextBlock {Text="本机截图排除自身可减少重影，但向日葵和录屏可能看不到课表；关闭此选项会恢复原有捕获状态。WGC 黄框受 Windows 授权及宿主能力限制。",FontSize=12,TextWrapping=TextWrapping.Wrap,Opacity=.8});
        var common=new StackPanel {Spacing=4};
        AddSlider(common,"Transparency","透明度",0,90,1,"%");
        AddSlider(common,"Blur","背景模糊",0,12,.5," px");
        AddSlider(common,"Refraction","折射强度",0,12,.5," px");
        AddSlider(common,"Gloss","液态光泽",0,1.5,.05,"");
        AddSlider(common,"Radius","圆角",0,36,1," px");
        AddSlider(common,"Contrast","背景对比度",.5,2,.05,"×");
        body.Children.Add(common);
        var colors=new StackPanel {Spacing=8};colors.Children.Add(new TextBlock {Text="文字与背景",FontWeight=Avalonia.Media.FontWeight.SemiBold});
        AddColor(colors,"ForegroundColor","字体颜色");AddColor(colors,"BackgroundColor","背景颜色");
        body.Children.Add(colors);

        var appearance=new StackPanel {Spacing=6};
        var appearanceSwitches=new Grid {ColumnDefinitions=new ColumnDefinitions("*,*")};
        appearanceSwitches.Children.Add(_dark);Grid.SetColumn(_solid,1);appearanceSwitches.Children.Add(_solid);appearance.Children.Add(appearanceSwitches);
        AddSlider(appearance,"Gray","底色灰度",0,100,1,"%");
        AddSlider(appearance,"Highlight","表面高光",0,1.5,.05,"");
        AddSlider(appearance,"Edge","亮边",0,1.5,.05,"");
        AddSlider(appearance,"Border","边框宽度",0,2,.1," px");
        AddSlider(appearance,"Shadow","阴影",0,.5,.01,"");
        body.Children.Add(Section("外观细节",appearance));

        var optics=new StackPanel {Spacing=6};
        AddSlider(optics,"LensWidth","透镜边宽",2,24,.5," px");
        AddSlider(optics,"Dispersion","边缘色散",0,1,.05,"");
        AddSlider(optics,"Saturation","饱和度",0,2,.05,"");
        AddSlider(optics,"OpticalFps","刷新上限",10,60,1," fps");
        optics.Children.Add(_followLight);
        body.Children.Add(Section("光学与性能",optics));
        body.Children.Add(Section("使用说明",new TextBlock {
            Text="调整即时生效，自动保存。本机截图排除自身会使课表不参与捕获；关闭本机模式或主题时恢复原状态。后方应用不支持取图时自动显示静态玻璃。\n光学模式仅支持 Windows；预览使用示例背景。px 参数按 DIP 计算，刷新率是上限。关闭主题会切回之前的主题。",
            TextWrapping=TextWrapping.Wrap,FontSize=12,Opacity=.8
        }));
        var scroll=new ScrollViewer {Name="GlassParametersScroll",Content=body,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
        Grid.SetRow(scroll,1);root.Children.Add(scroll);

        var footer=new Grid {ColumnDefinitions=new ColumnDefinitions("*,Auto"),Margin=new Thickness(0,12,0,0)};
        var status=new StackPanel {Spacing=3,Margin=new Thickness(0,0,12,0)};status.Children.Add(_status);status.Children.Add(_opticsStatus);footer.Children.Add(status);
        var done=new Button {Content=standalone?"完成":"独立窗口",VerticalAlignment=VerticalAlignment.Center};
        done.Click+=(_,_)=>{if(standalone)_controller.CloseWindow();else _controller.OpenWindow();};
        Grid.SetColumn(done,1);footer.Children.Add(done);Grid.SetRow(footer,2);root.Children.Add(footer);Content=root;

        _enabled.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.SetEnabled(_enabled.IsChecked==true);};
        _dark.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.Update(_controller.Settings with {Dark=_dark.IsChecked==true});};
        _solid.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.Update(_controller.Settings with {Mode=_solid.IsChecked==true?"solid":"glass"});};
        _optical.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.Update(_controller.Settings with {OpticalEnabled=_optical.IsChecked==true});};
        _followLight.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.Update(_controller.Settings with {FollowLight=_followLight.IsChecked==true});};
        _captureMode.SelectionChanged+=(_,_)=>{if(!_sync&&_captureMode.SelectedIndex>=0)_controller.Update(_controller.Settings with {UseWindowsGraphicsCapture=_captureMode.SelectedIndex==0,ExperimentalScreenCapture=_captureMode.SelectedIndex==2});};
        _exclude.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.Update(_controller.Settings with {ExcludeFromCapture=_exclude.IsChecked==true});};
        _pin.IsCheckedChanged+=(_,_)=>{if(!_sync)_controller.Update(_controller.Settings with {KeepSettingsOnTop=_pin.IsChecked==true});};
        AttachedToVisualTree+=(_,_)=>{_controller.Changed+=Refresh;_controller.Connect();Refresh();};
        DetachedFromVisualTree+=(_,_)=>{_controller.Changed-=Refresh;_controller.Flush();};
        Refresh();
    }
    private async Task TransferPreset(bool export)
    {
        if(!_importPreset.IsEnabled)return;
        _importPreset.IsEnabled=_exportPreset.IsEnabled=false;
        _presetStatus.Text="";
        try {
            var provider=TopLevel.GetTopLevel(this)?.StorageProvider
                ??throw new InvalidOperationException("当前窗口无法打开文件选择器。");
            var type=new FilePickerFileType("Liquid Glass 预设（JSON）") {Patterns=new[]{"*.json"},MimeTypes=new[]{"application/json"}};
            if(export) {
                var content=GlassPreset.Export(_controller.Settings);
                using var file=await provider.SaveFilePickerAsync(new FilePickerSaveOptions {
                    Title="导出 Liquid Glass 预设",SuggestedFileName=$"LiquidGlass-预设-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                    DefaultExtension="json",FileTypeChoices=new[]{type},ShowOverwritePrompt=true
                });
                if(file==null)return;
                await using(var stream=await file.OpenWriteAsync()) {
                    if(stream.CanSeek) {stream.Position=0;stream.SetLength(0);}
                    await using var writer=new StreamWriter(stream,new System.Text.UTF8Encoding(false),4096,leaveOpen:true);
                    await writer.WriteAsync(content);await writer.FlushAsync();
                }
                _presetStatus.Text="已导出预设："+file.Name;
            } else {
                var files=await provider.OpenFilePickerAsync(new FilePickerOpenOptions {
                    Title="导入 Liquid Glass 预设",AllowMultiple=false,FileTypeFilter=new[]{type}
                });
                if(files.Count==0)return;
                using var file=files[0];
                GlassSettings imported;
                await using(var stream=await file.OpenReadAsync())imported=await GlassPreset.ReadAsync(stream,_controller.Settings);
                _controller.Update(imported);
                _presetStatus.Text="已导入预设，参数自动保存："+file.Name;
            }
        } catch(Exception e) {
            _presetStatus.Text=(export?"导出失败：":"导入失败：")+(e is System.Text.Json.JsonException?"文件格式或参数类型不正确。":e.Message);
        } finally {_importPreset.IsEnabled=_exportPreset.IsEnabled=true;}
    }
    private void AddColor(StackPanel parent,string key,string label) {
        var panel=new StackPanel {Spacing=4};var row=new Grid {ColumnDefinitions=new ColumnDefinitions("90,*")};
        row.Children.Add(new TextBlock {Text=label,VerticalAlignment=VerticalAlignment.Center});
        var box=new TextBox {Watermark="自动，或输入 #RRGGBB",MaxLength=7};Grid.SetColumn(box,1);row.Children.Add(box);panel.Children.Add(row);_colors[key]=box;
        box.TextChanged+=(_,_)=>{if(_sync)return;var text=box.Text?.Trim()??"";var valid=text.Length==0||(text.Length==7&&text[0]=='#'&&text[1..].All(Uri.IsHexDigit));box.BorderBrush=valid?null:Brushes.OrangeRed;if(valid)_controller.Update(key=="ForegroundColor"?_controller.Settings with {ForegroundColor=text}:_controller.Settings with {BackgroundColor=text});};
        var palette=new WrapPanel();foreach(var color in new[]{"","#FFFFFF","#14242E","#000000","#233047","#F4F6FA"}) {
            var choice=color;var button=new Button {Content=color.Length==0?(object)"自动":new Border {Width=16,Height=16,CornerRadius=new CornerRadius(3),BorderThickness=new Thickness(1),BorderBrush=Brushes.Gray,Background=new SolidColorBrush(Color.Parse(color))},Foreground=color.Length==0?null:new SolidColorBrush(Color.Parse(color)),Margin=new Thickness(0,0,6,0),MinWidth=38};
            ToolTip.SetTip(button,color.Length==0?"跟随明暗模式":color);Avalonia.Automation.AutomationProperties.SetName(button,label+" "+(color.Length==0?"自动":color));
            button.Click+=(_,_)=>_controller.Update(key=="ForegroundColor"?_controller.Settings with {ForegroundColor=choice}:_controller.Settings with {BackgroundColor=choice});palette.Children.Add(button);
        }panel.Children.Add(palette);parent.Children.Add(panel);
    }
    private static Expander Section(string title,Control content)=>new() {Header=title,Content=content,IsExpanded=false,HorizontalAlignment=HorizontalAlignment.Stretch};
    private void AddSlider(StackPanel body,string key,string name,double min,double max,double step,string unit)
    {
        var row=new Grid {ColumnDefinitions=new ColumnDefinitions("86,*,54"),MinHeight=34};
        row.Children.Add(new TextBlock {Text=name,FontSize=13,VerticalAlignment=VerticalAlignment.Center});
        var slider=new Slider {Minimum=min,Maximum=max,TickFrequency=step,IsSnapToTickEnabled=true,Margin=new Thickness(8,0,10,0),Tag=unit};
        Avalonia.Automation.AutomationProperties.SetName(slider,name);Grid.SetColumn(slider,1);row.Children.Add(slider);
        var value=new TextBlock {FontSize=12,Opacity=.8,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(value,2);row.Children.Add(value);_sliders[key]=(slider,value);body.Children.Add(row);
        slider.PropertyChanged+=(_,e)=> {
            if(_sync||e.Property!=Slider.ValueProperty)return;
            var p=_controller.Settings;var v=Math.Round(slider.Value/step)*step;
            _controller.Update(key switch {
                "Transparency"=>p with {Transparency=v},"Gray"=>p with {Gray=v},"Highlight"=>p with {Highlight=v},"Gloss"=>p with {Gloss=v},
                "Edge"=>p with {Edge=v},"Border"=>p with {Border=v},"Shadow"=>p with {Shadow=v},"Radius"=>p with {Radius=v},
                "Refraction"=>p with {Refraction=v},"LensWidth"=>p with {LensWidth=v},"Blur"=>p with {Blur=v},
                "Contrast"=>p with {Contrast=v},"Dispersion"=>p with {Dispersion=v},"Saturation"=>p with {Saturation=v},_=>p with {OpticalFps=v}
            });
        };
    }
    private void Refresh()
    {
        _sync=true;
        try {
            var p=_controller.Settings;_enabled.IsChecked=_controller.Enabled;_dark.IsChecked=p.Dark;_solid.IsChecked=p.Mode=="solid";
            _optical.IsChecked=p.OpticalEnabled;_optical.IsEnabled=_controller.CanUseOptics&&p.Mode=="glass";
            _followLight.IsChecked=p.FollowLight;_followLight.IsEnabled=_controller.CanUseOptics&&p.Mode=="glass";
            _captureMode.SelectedIndex=p.UseWindowsGraphicsCapture?0:p.ExperimentalScreenCapture?2:1;
            _exclude.IsChecked=p.ExcludeFromCapture;_exclude.IsVisible=p.ExperimentalScreenCapture&&!p.UseWindowsGraphicsCapture;
            foreach(var (name,box) in _colors)if(!box.IsFocused)box.Text=(string)typeof(GlassSettings).GetProperty(name)!.GetValue(p)!;
            _pin.IsChecked=p.KeepSettingsOnTop;_preview.Update(p);_status.Text=_controller.Status;_opticsStatus.Text=_controller.OpticalStatus;
            ToolTip.SetTip(_opticsStatus,_controller.OpticalStatus);
            ToolTip.SetTip(_status,_controller.Status);
            foreach(var (key,(slider,value)) in _sliders) {
                var n=(double)typeof(GlassSettings).GetProperty(key)!.GetValue(p)!;slider.Value=n;value.Text=n.ToString("0.##")+slider.Tag;
                slider.IsEnabled=!(key=="Transparency"&&p.Mode=="solid")&&!(p.Mode!="glass"&&key is "Gloss" or "Refraction" or "LensWidth" or "Blur" or "Dispersion" or "Saturation" or "OpticalFps");
            }
        } finally {_sync=false;}
    }
}
