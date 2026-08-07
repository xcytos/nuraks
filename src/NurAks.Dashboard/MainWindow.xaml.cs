using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public sealed partial class MainWindow : Window
{
    private MainViewModel ViewModel => App.ViewModel!;

    public MainWindow()
    {
        this.InitializeComponent();
        this.Title = "NurAks Dashboard";
        ExtendsContentIntoTitleBar = true;
        ContentFrame.Navigate(typeof(HomePage));
    }

    private void NavButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
        {
            Type pageType = tag switch
            {
                "Home" => typeof(HomePage),
                "EdgeLighting" => typeof(EdgeLightingPage),
                "Colors" => typeof(ColorsPage),
                "Animations" => typeof(AnimationsPage),
                "Presets" => typeof(PresetsPage),
                "Settings" => typeof(SettingsPage),
                _ => typeof(HomePage)
            };
            try
            {
                ContentFrame.Navigate(pageType);
            }
            catch (Exception ex)
            {
                var logPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "NurAks", "crash.log");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(logPath)!);
                System.IO.File.AppendAllText(logPath,
                    $"[{DateTime.Now}] NAVIGATE to {tag}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}\n---\n");
                throw;
            }
        }
    }
}
