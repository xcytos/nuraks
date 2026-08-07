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

        NavView.SelectedItem = NavView.MenuItems[0];
        ContentFrame.Navigate(typeof(HomePage));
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
                "Animations" => typeof(AnimationsPage),
                "Presets" => typeof(PresetsPage),
                "Settings" => typeof(SettingsPage),
                _ => typeof(HomePage)
            };

            ContentFrame.Navigate(pageType);
        }
    }
}
