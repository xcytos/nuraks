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

        ViewModel.NavigateRequested += OnNavigateRequested;

        NavView.SelectedItem = NavView.MenuItems[0];
        ContentFrame.Navigate(typeof(HomePage));
    }

    private void OnNavigateRequested(string page)
    {
        var target = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), page, StringComparison.OrdinalIgnoreCase));

        if (target != null)
        {
            NavView.SelectedItem = target;
        }
    }

    private void NavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item)
        {
            string pageTag = item.Tag?.ToString() ?? "Home";
            Type pageType = pageTag switch
            {
                "Home" => typeof(HomePage),
                "EdgeLighting" => typeof(EdgeLightingPage),
                "Colors" => typeof(ColorsPage),
                "ColorService" => typeof(ColorServicePage),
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
                    $"[{DateTime.Now}] NAVIGATE to {pageTag}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}\n---\n");
                throw;
            }
        }
    }
}
