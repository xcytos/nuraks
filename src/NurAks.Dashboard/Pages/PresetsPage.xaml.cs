using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public sealed partial class PresetsPage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;
    private PresetsViewModel _viewModel;

    public PresetsPage()
    {
        this.InitializeComponent();
        _viewModel = new PresetsViewModel(ViewModel);
        LoadPresets();
    }

    private void LoadPresets()
    {
        BuiltInPresetsList.ItemsSource = ViewModel.PresetManager.GetBuiltInPresets().ToList();
        CustomPresetsList.ItemsSource = ViewModel.PresetManager.GetCustomPresets().ToList();
    }

    private void SavePreset_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SaveCurrentAsPresetCommand.Execute(null);
        LoadPresets();
    }
}
