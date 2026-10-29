using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.DependencyInjection;
using NurAks.DesktopInspector.UI.ViewModels;
using NurAks.DesktopInspector.UI.Views;

namespace NurAks.DesktopInspector.UI;

public partial class App : Application
{
    public IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
    }

    public static T GetService<T>()
    {
        return ((App)Application.Current).Services.GetRequiredService<T>();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();

        var mainWindow = new MainWindow();
        mainWindow.Activate();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<MainWindowViewModel>();
        services.AddTransient<TopologyExplorerViewModel>();
        services.AddTransient<PropertyInspectorViewModel>();
        services.AddTransient<DesktopMapViewModel>();
        services.AddTransient<ZOrderExplorerViewModel>();
        services.AddTransient<WallpaperDiagnosticsViewModel>();
        services.AddTransient<EventLogViewModel>();
        services.AddTransient<SettingsViewModel>();
    }
}
