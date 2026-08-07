using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NurAks.Common.Models;
using NurAks.Dashboard.Controls;
using NurAks.Dashboard.ViewModels;
using GradientStop = NurAks.Common.Models.GradientStop;

namespace NurAks.Dashboard;

public sealed partial class ColorsPage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;
    private GradientConfig? _selectedGradient;
    private bool _loading;
    private readonly DispatcherTimer _renameDebounce;

    public ColorsPage()
    {
        this.InitializeComponent();
        this.Loaded += OnLoaded;
        _renameDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _renameDebounce.Tick += (s, e) =>
        {
            _renameDebounce.Stop();
            ViewModel.ApplyConfig();
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RefreshGradientList();
    }

    private void RefreshGradientList(bool autoSelect = true)
    {
        _loading = true;
        var gradients = ViewModel.Config.EdgeLighting.Gradients;
        GradientListView.ItemsSource = null;
        GradientListView.ItemsSource = gradients;

        if (autoSelect && gradients.Count > 0)
        {
            if (_selectedGradient == null || !gradients.Any(g => g.Id == _selectedGradient.Id))
            {
                GradientListView.SelectedIndex = 0;
                SelectGradient(gradients[0]);
            }
            else
            {
                var idx = gradients.FindIndex(g => g.Id == _selectedGradient.Id);
                GradientListView.SelectedIndex = idx;
            }
        }
        else if (gradients.Count == 0)
        {
            EditorPanel.Visibility = Visibility.Collapsed;
        }
        _loading = false;
    }

    private void GradientListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (GradientListView.SelectedItem is GradientConfig gradient)
        {
            SelectGradient(gradient);
        }
    }

    private void SelectGradient(GradientConfig gradient)
    {
        _selectedGradient = gradient;
        EditorPanel.Visibility = Visibility.Visible;
        _loading = true;
        GradientNameBox.Text = gradient.Name;
        RebuildStops();
        UpdateEdgeChecks();
        _loading = false;
    }

    private void RebuildStops()
    {
        while (StopsPanel.Children.Count > 0)
            StopsPanel.Children.RemoveAt(StopsPanel.Children.Count - 1);
        if (_selectedGradient == null) return;

        int index = 0;
        foreach (var stop in _selectedGradient.Stops)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };

            var label = new TextBlock
            {
                Text = index == 0 ? "Primary" : $"Secondary {index}",
                Width = 90,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.8
            };
            row.Children.Add(label);

            var swatch = new Border
            {
                Width = 28,
                Height = 20,
                CornerRadius = new CornerRadius(3),
                BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1)
            };
            swatch.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, stop.Red, stop.Green, stop.Blue));
            row.Children.Add(swatch);

            var hexText = new TextBlock
            {
                Text = stop.GetColorAsHex(),
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.7
            };
            row.Children.Add(hexText);

            var pickButton = new Button
            {
                Content = "Pick Color",
                Tag = index
            };
            pickButton.Click += async (s, args) =>
            {
                if (_selectedGradient == null) return;
                var stopIndex = (int)(s as Button)!.Tag!;
                var stop = _selectedGradient.Stops[stopIndex];
                var initial = Windows.UI.Color.FromArgb(255, stop.Red, stop.Green, stop.Blue);
                var color = await ColorPickerDialog.PickColorAsync(this.XamlRoot, $"Pick {_selectedGradient.Name} Color", initial);
                if (color.HasValue)
                {
                    stop.Red = color.Value.R;
                    stop.Green = color.Value.G;
                    stop.Blue = color.Value.B;
                    RebuildStops();
                    ViewModel.ApplyConfig();
                }
            };
            row.Children.Add(pickButton);

            if (index > 0)
            {
                var removeButton = new Button { Content = "Remove", Tag = index };
                removeButton.Click += (s, args) =>
                {
                    if (_selectedGradient == null) return;
                    int stopIndex = (int)(s as Button)!.Tag!;
                    if (_selectedGradient.Stops.Count > 1)
                    {
                        _selectedGradient.Stops.RemoveAt(stopIndex);
                        NormalizeOffsets();
                        RebuildStops();
                        ViewModel.ApplyConfig();
                    }
                };
                row.Children.Add(removeButton);
            }

            StopsPanel.Children.Add(row);
            index++;
        }

        AddColorButton.IsEnabled = _selectedGradient.Stops.Count < 3;
    }

    private void GradientNameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _selectedGradient == null) return;
        _selectedGradient.Name = GradientNameBox.Text;
        _renameDebounce.Stop();
        _renameDebounce.Start();
    }

    private void AddGradient_Click(object sender, RoutedEventArgs e)
    {
        var gradient = ViewModel.AddGradient($"Gradient {ViewModel.Config.EdgeLighting.Gradients.Count + 1}");
        _selectedGradient = gradient;
        RefreshGradientList(autoSelect: false);
        _loading = true;
        GradientListView.SelectedIndex = ViewModel.Config.EdgeLighting.Gradients.IndexOf(gradient);
        _loading = false;
        SelectGradient(gradient);
    }

    private void DeleteGradient_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedGradient == null) return;
        var id = _selectedGradient.Id;
        _selectedGradient = null;
        ViewModel.RemoveGradient(id);
        RefreshGradientList();
    }

    private void AddColor_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedGradient == null || _selectedGradient.Stops.Count >= 3) return;
        var last = _selectedGradient.Stops.Last();
        _selectedGradient.Stops.Add(new GradientStop
        {
            Red = last.Red,
            Green = last.Green,
            Blue = last.Blue,
            Offset = 1f
        });
        NormalizeOffsets();
        RebuildStops();
        ViewModel.ApplyConfig();
    }

    private void NormalizeOffsets()
    {
        if (_selectedGradient == null || _selectedGradient.Stops.Count == 0) return;
        int count = _selectedGradient.Stops.Count;
        for (int i = 0; i < count; i++)
        {
            _selectedGradient.Stops[i].Offset = count == 1 ? 0f : (float)i / (count - 1);
        }
    }

    private void UpdateEdgeChecks()
    {
        if (_selectedGradient == null) return;
        TopCheck.IsChecked = ViewModel.Config.EdgeLighting.Top.GradientId == _selectedGradient.Id;
        BottomCheck.IsChecked = ViewModel.Config.EdgeLighting.Bottom.GradientId == _selectedGradient.Id;
        LeftCheck.IsChecked = ViewModel.Config.EdgeLighting.Left.GradientId == _selectedGradient.Id;
        RightCheck.IsChecked = ViewModel.Config.EdgeLighting.Right.GradientId == _selectedGradient.Id;
    }

    private void EdgeCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || _selectedGradient == null) return;

        var edge = (sender as CheckBox)?.Name switch
        {
            "TopCheck" => ViewModel.Config.EdgeLighting.Top,
            "BottomCheck" => ViewModel.Config.EdgeLighting.Bottom,
            "LeftCheck" => ViewModel.Config.EdgeLighting.Left,
            "RightCheck" => ViewModel.Config.EdgeLighting.Right,
            _ => null
        };

        if (edge == null) return;
        edge.GradientId = (sender as CheckBox)!.IsChecked == true ? _selectedGradient.Id : string.Empty;
        ViewModel.ApplyConfig();
    }
}
