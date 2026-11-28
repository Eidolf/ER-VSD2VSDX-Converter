using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Vsd2Vsdx.Gui;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

public sealed class App : Application
{
    public ThemeManager Themes { get; private set; } = null!;

    public override void Initialize()
    {
        var fluent = new FluentTheme();
        Styles.Add(fluent);
        Styles.Add(new Style(selector => selector.OfType<Control>())
        {
            Setters = { new Setter(Animatable.TransitionsProperty, null) },
        });
        Themes = new ThemeManager(this, fluent);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
