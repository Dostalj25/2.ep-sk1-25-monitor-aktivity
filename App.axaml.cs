using System.Diagnostics;
using ActivityMonitor.Services;
using ActivityMonitor.ViewModels;
using ActivityMonitor.Views;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace ActivityMonitor;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // Never let an exception from a UI handler take the whole app down.
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            Debug.WriteLine($"UI exception: {e.Exception}");
            e.Handled = true;
        };

        var settings = SettingsService.Load();
        ThemeService.Apply(settings);
        ActualThemeVariantChanged += (_, _) => ThemeService.RefreshAccent();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vm = new MainWindowViewModel(settings);
            desktop.MainWindow = new MainWindow { DataContext = vm };
            desktop.Exit += (_, _) => vm.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
