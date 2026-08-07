using Microsoft.UI.Xaml;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public partial class App : Application
{
    public static MainViewModel? ViewModel { get; private set; }

    public App()
    {
        this.InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        ViewModel = new MainViewModel();
        await ViewModel.InitializeAsync();

        MainWindow = new MainWindow();
        MainWindow.Activate();
    }

    public static Window? MainWindow { get; private set; }
}
