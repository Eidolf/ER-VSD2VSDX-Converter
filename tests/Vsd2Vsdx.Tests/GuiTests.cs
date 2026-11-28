using System.Security.Cryptography;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Serilog;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Gui;
using Vsd2Vsdx.Providers.LibreOffice;

namespace Vsd2Vsdx.Tests;

public class GuiTests
{
    [Fact]
    public void Portable_directories_and_explicit_executables_are_resolved_without_fallback()
    {
        using var temp = new TempDir();
        var executable = OperatingSystem.IsWindows() ? "soffice.exe" : "soffice";
        var path = temp.File(Path.Combine("portable", "App", "libreoffice", "program", executable));
        Assert.Equal(path, GuiConversion.FindSelectedLibreOffice(Path.Combine(temp.Path, "portable")));
        Assert.Equal(path, GuiConversion.FindSelectedLibreOffice(path));
        Assert.Null(GuiConversion.FindSelectedLibreOffice(temp.File("other")));
        Assert.Null(GuiConversion.FindSelectedLibreOffice(Path.Combine(temp.Path, "missing")));
    }

    [Fact]
    public void Automatic_search_finds_a_libreoffice_subfolder_next_to_the_application()
    {
        using var temp = new TempDir();
        var executable = OperatingSystem.IsWindows() ? "soffice.exe" : "soffice";
        var appDirectory = Path.Combine(temp.Path, "app");
        var expected = temp.File(Path.Combine("app", "libreoffice", "program", executable));

        Assert.Equal(expected, SofficeLocator.FindFrom(null, null, appDirectory, string.Empty));
    }

    [Fact]
    public async Task Missing_selection_does_not_fall_back_to_another_installation()
    {
        using var temp = new TempDir();
        using var log = new LoggerConfiguration().CreateLogger();
        var source = temp.File("source.vsd");
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            GuiConversion.RunAsync(source, false, temp.Path, Path.Combine(temp.Path, "missing"), "libreoffice", log));
        Assert.Contains("LibreOffice", error.Message);
    }

    [Fact]
    public async Task Real_conversion_generates_warning_report_preserves_source_and_skips_existing_output()
    {
        if (SofficeLocator.Find() is null) return;
        using var temp = new TempDir();
        using var log = new LoggerConfiguration().CreateLogger();
        var input = Path.Combine(temp.Path, "input");
        var output = Path.Combine(temp.Path, "output");
        Directory.CreateDirectory(input);
        Directory.CreateDirectory(output);
        var source = Path.Combine(input, "drawing.vsd");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "tdf76829-datetime-format.vsd"), source);
        var before = SHA256.HashData(File.ReadAllBytes(source));
        var (report, path, error) = await GuiConversion.RunAsync(input, true, output, null, "libreoffice", log);
        Assert.Null(error);
        Assert.NotNull(path);
        Assert.Equal(ConversionStatus.SucceededWithWarnings, Assert.Single(report.Results).Status);
        Assert.Contains(ConversionResult.UnverifiedFidelityWarning, File.ReadAllText(path));
        Assert.True(File.Exists(Path.Combine(output, "drawing.vsdx")));
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(source)));

        var (second, secondPath, secondError) = await GuiConversion.RunAsync(source, false, output, null, "libreoffice", log);
        Assert.Null(secondError);
        Assert.Equal(ConversionStatus.Skipped, Assert.Single(second.Results).Status);
        Assert.NotEqual(path, secondPath);
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(source)));

        var progress = new InlineProgress<BatchProgress>(p =>
        {
            if (p.Completed == p.Total && p.Total > 0)
                Directory.Move(output, output + "-moved");
        });
        var (third, thirdPath, thirdError) = await GuiConversion.RunAsync(source, false, output, null, "libreoffice", log, progress);
        Assert.Equal(ConversionStatus.Skipped, Assert.Single(third.Results).Status);
        Assert.Null(thirdPath);
        Assert.NotNull(thirdError);
    }

    [Fact]
    public async Task Window_initializes_without_a_desktop_display()
    {
        using var temp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        await session.Dispatch(async () =>
        {
            var window = new MainWindow();
            window.Show();
            try
            {
                Assert.Equal("VSD2VSDX – Konverter", window.Title);
                var controls = window.GetVisualDescendants().ToList();
                var choices = controls.OfType<ComboBox>().ToList();
                var theme = Assert.Single(choices, x => x.SelectedItem is UiTheme { Id: "standard" });
                var mode = Assert.Single(choices, x => Equals(x.SelectedItem, "System"));
                var source = Assert.Single(controls.OfType<TextBox>(), x => AutomationProperties.GetName(x) == "Ausgewählte Quelle");
                var destination = Assert.Single(controls.OfType<TextBox>(), x => AutomationProperties.GetName(x) == "Ausgewählter Zielordner");
                var details = Assert.Single(controls.OfType<TextBox>(), x => AutomationProperties.GetName(x) == "Ergebnisdetails und Warnungen");
                var start = Assert.Single(controls.OfType<Button>(), b => Equals(b.Content, "Konvertierung starten"));
                var openReport = Assert.Single(controls.OfType<Button>(), b => Equals(b.Content, "Bericht öffnen"));
                Assert.Contains(controls.OfType<Button>(), b => Equals(b.Content, "Installationshilfe"));
                Assert.Contains(controls.OfType<Button>(), b => Equals(b.Content, "Offizielle LibreOffice-Downloads"));
                Assert.Contains(controls.OfType<Button>(), b => Equals(b.Content, "Portable-Version-Hinweise"));
                source.Text = "beispiel.vsd";
                var app = (App)Application.Current!;
                Assert.True(app.TryGetResource("AccentButtonBackground", ThemeVariant.Light, out var initial));
                var originalAccent = ((ISolidColorBrush)initial!).Color;
                Assert.True(theme.Focus());
                Assert.True(theme.IsFocused);
                theme.SelectedIndex = 1;
                Assert.True(theme.IsFocused);
                Assert.True(app.TryGetResource("AccentButtonBackground", ThemeVariant.Light, out var changed));
                Assert.NotEqual(originalAccent, ((ISolidColorBrush)changed!).Color);
                mode.SelectedIndex = 2;
                Assert.Equal(ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
                Assert.Equal("beispiel.vsd", source.Text);
                mode.SelectedIndex = 1;
                Assert.Equal(ThemeVariant.Light, Application.Current.RequestedThemeVariant);
                mode.SelectedIndex = 0;
                Assert.Equal(ThemeVariant.Default, Application.Current.RequestedThemeVariant);

                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(
                    Assert.Single(controls.OfType<TextBlock>(), x => x.Text == "Bereit.")));
                Assert.Throws<ArgumentException>(() => app.Themes.Activate("missing"));
                Assert.Throws<ArgumentException>(() => app.Themes.Register(
                    new UiTheme("invalid", "Invalid", new ThemePalette(), new ThemePalette())));
                var original = app.Themes.Themes[0];
                Assert.Throws<ArgumentException>(() => app.Themes.Register(
                    new UiTheme("bad-contrast", "Bad contrast", original.Light with { Text = original.Light.Background }, original.Dark)));
                Assert.Throws<ArgumentNullException>(() => app.Themes.Register(
                    new UiTheme("missing-dark", "Missing dark", original.Light, null!)));
                Assert.Equal(2, app.Themes.Themes.Count);
                app.Themes.Register(original with { Id = "extension", Name = "Extension" });
                foreach (var registered in app.Themes.Themes)
                {
                    app.Themes.Activate(registered.Id);
                    foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
                    {
                        app.RequestedThemeVariant = variant;
                        var palette = variant == ThemeVariant.Light ? registered.Light : registered.Dark;
                        Assert.True(Contrast(palette.Text, palette.Background) >= 4.5);
                        Assert.True(Contrast(palette.TextMuted, palette.Background) >= 4.5);
                        Assert.True(Contrast(palette.Text, palette.Surface) >= 4.5);
                        Assert.True(Contrast(palette.TextOnAccent, palette.Accent) >= 4.5);
                        Assert.True(Contrast(palette.TextOnAccent, palette.AccentHover) >= 4.5);
                        Assert.True(Contrast(palette.TextOnAccent, palette.AccentActive) >= 4.5);
                        Assert.True(Contrast(palette.Accent, palette.Background) >= 3);
                        Assert.True(Contrast(palette.Border, palette.Background) >= 3);
                        Assert.True(Contrast(palette.Focus, palette.Background) >= 3);
                        foreach (var color in new[] { palette.Success, palette.Warning, palette.Danger, palette.Info })
                            Assert.True(Contrast(color, palette.Background) >= 4.5);
                        Assert.True(app.TryGetResource("er.color.background", variant, out var background));
                        Assert.Equal(palette.Background, ((ISolidColorBrush)background!).Color);
                        foreach (var role in new[] { "surface", "surfaceElevated", "text", "textMuted", "textOnAccent",
                                     "accent", "accentHover", "accentActive", "border", "focus", "success", "warning", "danger", "info" })
                        {
                            Assert.True(app.TryGetResource("er.color." + role, variant, out var value), role);
                            Assert.IsAssignableFrom<ISolidColorBrush>(value);
                        }
                        foreach (var role in new[] { "font.family", "font.sizeBody", "font.sizeHeading", "font.lineHeight",
                                     "space.small", "space.medium", "space.large", "radius.control", "radius.surface",
                                     "shadow.surface", "motion.duration", "motion.easing" })
                            Assert.True(app.TryGetResource("er." + role, variant, out _), role);
                        Assert.True(app.TryGetResource("AccentButtonBackground", variant, out var accent));
                        Assert.Equal(palette.Accent, ((ISolidColorBrush)accent!).Color);
                        window.UpdateLayout();
                        var presenter = Assert.Single(start.GetVisualDescendants().OfType<ContentPresenter>(),
                            x => x.Name == "PART_ContentPresenter");
                        Assert.Equal(palette.Accent, ((ISolidColorBrush)presenter.Background!).Color);
                        var center = start.TranslatePoint(new Point(start.Bounds.Width / 2, start.Bounds.Height / 2), window);
                        Assert.NotNull(center);
                        window.MouseMove(center.Value, RawInputModifiers.None);
                        Assert.Equal(palette.AccentHover, ((ISolidColorBrush)presenter.Background!).Color);
                        window.MouseDown(center.Value, MouseButton.Left, RawInputModifiers.None);
                        Assert.Equal(palette.AccentActive, ((ISolidColorBrush)presenter.Background!).Color);
                        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
                        window.MouseUp(new Point(1, 1), MouseButton.Left, RawInputModifiers.None);
                    }
                }
                theme.SelectedIndex = 0;
                mode.SelectedIndex = 1;
                Assert.Null(start.Transitions);
                Assert.True(theme.Focus());
                window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                Assert.True(mode.IsKeyboardFocusWithin);

                if (SofficeLocator.Find() is not null)
                {
                    var input = Path.Combine(temp.Path, "drawing.vsd");
                    File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "tdf76829-datetime-format.vsd"), input);
                    source.Text = input;
                    destination.Text = temp.Path;
                    start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    for (var i = 0; i < 300 && !openReport.IsEnabled; i++)
                        await Task.Delay(100);
                    Assert.True(openReport.IsEnabled);
                    Assert.Contains(ConversionResult.UnverifiedFidelityWarning, details.Text);
                    var reportPath = Assert.Single(Directory.GetFiles(temp.Path, "vsd2vsdx-report-*.txt"));
                    openReport.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var reportWindow = Assert.Single(window.OwnedWindows);
                    var reportText = Assert.IsType<TextBox>(reportWindow.Content);
                    Assert.Contains(ConversionResult.UnverifiedFidelityWarning, reportText.Text);
                    reportWindow.Close();
                    File.Delete(reportPath);
                    openReport.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Contains(controls.OfType<TextBlock>(), x => x.Text?.StartsWith("Fehler beim Öffnen des Berichts:") == true);
                }

            }
            finally { window.Close(); }
        }, CancellationToken.None);
    }

    private static double Contrast(Color a, Color b)
    {
        static double Luminance(Color color)
        {
            static double Linear(byte value)
            {
                var x = value / 255d;
                return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        }
        var first = Luminance(a);
        var second = Luminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }
}

internal sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}

public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
