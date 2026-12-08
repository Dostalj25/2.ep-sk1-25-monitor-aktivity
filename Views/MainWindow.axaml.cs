using ActivityMonitor.ViewModels;
using Avalonia;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;

namespace ActivityMonitor.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Mica on Windows 11, Acrylic on Windows 10 / macOS, solid color elsewhere.
        TransparencyLevelHint = [WindowTransparencyLevel.Mica, WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.None];
        UpdateBackdrop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualTransparencyLevelProperty) UpdateBackdrop();
    }

    private void UpdateBackdrop()
    {
        if (FallbackBackground is null) return;
        var level = ActualTransparencyLevel;
        FallbackBackground.Opacity = level == WindowTransparencyLevel.Mica ? 0
            : level == WindowTransparencyLevel.AcrylicBlur ? 0.75
            : 1;
    }

    private void OnNavigationSelectionChanged(object? sender, NavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItem is NavigationViewItem { Tag: string key } && DataContext is MainWindowViewModel vm)
            vm.Navigate(key);
    }
}
