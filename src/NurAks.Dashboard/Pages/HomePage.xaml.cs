using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace NurAks.Dashboard;

public sealed partial class HomePage : Page
{
    private ViewModels.MainViewModel ViewModel => App.ViewModel!;

    public HomePage()
    {
        this.InitializeComponent();
    }

    private void EdgeLightingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        ViewModel.ToggleEdgeLightingCommand.Execute(null);
    }
}
