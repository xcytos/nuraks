using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NurAks.Common;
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

        DebugLog.Log("[DEBUG] MainWindow: constructor START");
        NavView.SelectedItem = NavView.MenuItems[0];
        DebugLog.Log("[DEBUG] MainWindow: navigating to HomePage");
         ContentFrame.Navigate(typeof(WallpaperPage));
        DebugLog.Log("[DEBUG] MainWindow: constructor done");
    }

    private void OnNavigateRequested(string page)
    {
        DebugLog.Log($"[DEBUG] MainWindow: OnNavigateRequested('{page}')");

        if (page.StartsWith("Editor:", StringComparison.Ordinal))
        {
            var patternId = page.Substring("Editor:".Length);
            DebugLog.Log($"[DEBUG] MainWindow: navigating to Editor for '{patternId}'");
            ContentFrame.Navigate(typeof(WallpaperEditorPage), patternId);
            return;
        }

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
            DebugLog.Log($"[DEBUG] MainWindow: NavigationView selecting '{pageTag}'");
            Type pageType = pageTag switch
            {
                "Home" => typeof(HomePage),
                "EdgeLighting" => typeof(EdgeLightingPage),
                "Wallpaper" => typeof(WallpaperPage),
                "Colors" => typeof(ColorsPage),
                "ColorService" => typeof(ColorServicePage),
                "Presets" => typeof(PresetsPage),
                "Settings" => typeof(SettingsPage),
                _ => typeof(HomePage)
            };

            try
            {
                DebugLog.Log($"[DEBUG] MainWindow: ContentFrame.Navigate(typeof({pageType.Name}))");
                ContentFrame.Navigate(pageType);
                DebugLog.Log($"[DEBUG] MainWindow: Navigation completed successfully");
            }
            catch (Exception ex)
            {
                DebugLog.LogError(ex, $"MainWindow: NAVIGATE to {pageTag}");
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
