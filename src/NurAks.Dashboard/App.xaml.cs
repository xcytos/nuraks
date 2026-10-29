using Microsoft.UI.Xaml;
using NurAks.Common;
using NurAks.Dashboard.ViewModels;
using System.Diagnostics;
using System.IO;

namespace NurAks.Dashboard;

public partial class App : Application
{
    public static MainViewModel? ViewModel { get; private set; }

    public App()
    {
        this.InitializeComponent();
        this.UnhandledException += App_UnhandledException;
    }

    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        DebugLog.LogError($"Unhandled exception: {e.Exception}");
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NurAks", "crash.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        File.AppendAllText(logPath,
            $"[{DateTime.Now}] UNHANDLED: {e.Exception}\n{e.Exception.StackTrace}\n---\n");
        e.Handled = true;
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        DebugLog.Clear();
        DebugLog.Log("[DEBUG] App.OnLaunched START");
        try
        {
            ViewModel = new MainViewModel();
            DebugLog.Log("[DEBUG] App.OnLaunched: MainViewModel created");
            await ViewModel.InitializeAsync();
            DebugLog.Log("[DEBUG] App.OnLaunched: ViewModel initialized");

            MainWindow = new MainWindow();
            DebugLog.Log("[DEBUG] App.OnLaunched: MainWindow created");
            MainWindow.Activate();
            DebugLog.Log("[DEBUG] App.OnLaunched: MainWindow activated");
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "App.OnLaunched");
            var logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "NurAks", "crash.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.AppendAllText(logPath,
                $"[{DateTime.Now}] LAUNCH: {ex}\n{ex.StackTrace}\n---\n");
            throw;
        }
    }

    public static Window? MainWindow { get; private set; }
}
