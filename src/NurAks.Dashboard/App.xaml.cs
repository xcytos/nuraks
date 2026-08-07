using Microsoft.UI.Xaml;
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
        try
        {
            ViewModel = new MainViewModel();
            await ViewModel.InitializeAsync();

            MainWindow = new MainWindow();
            MainWindow.Activate();
        }
        catch (Exception ex)
        {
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
