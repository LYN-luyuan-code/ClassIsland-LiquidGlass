using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LiquidGlass.Plugin;

[PluginEntrance]
public sealed class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        var controller = new GlassController(PluginConfigFolder);
        services.AddSingleton(controller);
        services.AddSettingsPage<GlassSettingsPage>();
        AppBase.Current.AppStarted += (_, _) => Dispatcher.UIThread.Post(() => {
            controller.Connect();
            var welcome = Path.Combine(PluginConfigFolder, "settings-page-opened");
            if (File.Exists(welcome)) return;
            try {
                controller.OpenWindow();
                File.WriteAllText(welcome, "Settings window opened after first installation.");
            } catch { /* A failed welcome page must not prevent ClassIsland startup. */ }
        });
        AppBase.Current.AppStopping += (_, _) => controller.Shutdown();
    }
}
