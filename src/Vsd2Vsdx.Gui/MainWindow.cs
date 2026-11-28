using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using System.ComponentModel;
using System.Diagnostics;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Hosting;
using Vsd2Vsdx.Providers.LibreOffice;

namespace Vsd2Vsdx.Gui;

public sealed class MainWindow : Window
{
    private readonly TextBox _source = new() { IsReadOnly = true, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _destination = new() { IsReadOnly = true, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _provider = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _providerInfo = Text();
    private readonly TextBlock _libreOfficeInfo = Text();
    private readonly StackPanel _libreOfficeHelp = new() { Spacing = 8, IsVisible = false };
    private readonly TextBlock _status = Text();
    private readonly TextBox _details = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 160 };
    private readonly Button _start = new() { Content = "Konvertierung starten" };
    private readonly Button _openReport = new() { Content = "Bericht öffnen", IsEnabled = false };
    private readonly StackPanel _inputs = new() { Spacing = 8 };
    private bool _folder;
    private bool _running;
    private int _runNumber;
    private string? _soffice;
    private string? _reportPath;

    public MainWindow()
    {
        Title = "VSD2VSDX – Konverter";
        Width = 850;
        Height = 820;
        MinWidth = 320;
        MinHeight = 320;
        this.Bind(BackgroundProperty, new DynamicResourceExtension("er.color.background"));
        this.Bind(ForegroundProperty, new DynamicResourceExtension("er.color.text"));
        this.Bind(FontFamilyProperty, new DynamicResourceExtension("er.font.family"));
        this.Bind(FontSizeProperty, new DynamicResourceExtension("er.font.sizeBody"));
        _start.Classes.Add("accent");
        AutomationProperties.SetName(_source, "Ausgewählte Quelle");
        AutomationProperties.SetName(_destination, "Ausgewählter Zielordner");
        AutomationProperties.SetName(_provider, "Konvertierungsanbieter");
        AutomationProperties.SetName(_details, "Ergebnisdetails und Warnungen");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);

        var themes = ((App)Application.Current!).Themes;
        var theme = new ComboBox { ItemsSource = themes.Themes, SelectedIndex = 0 };
        var mode = new ComboBox { ItemsSource = new[] { "System", "Hell", "Dunkel" }, SelectedIndex = 0 };
        AutomationProperties.SetName(theme, "Theme");
        AutomationProperties.SetName(mode, "Helligkeitsmodus");
        theme.SelectionChanged += (_, _) =>
        {
            if (theme.SelectedItem is UiTheme selected)
                themes.Activate(selected.Id);
        };
        mode.SelectionChanged += (_, _) => Application.Current!.RequestedThemeVariant = mode.SelectedIndex switch
        {
            1 => ThemeVariant.Light,
            2 => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };

        var file = new Button { Content = "Datei auswählen" };
        var folder = new Button { Content = "Ordner auswählen" };
        var destination = new Button { Content = "Zielordner auswählen" };
        var chooseSoffice = new Button { Content = "LibreOffice-Datei auswählen" };
        var chooseSofficeFolder = new Button { Content = "LibreOffice-Ordner auswählen" };
        var search = new Button { Content = "Automatisch suchen" };
        var installationHelp = new Button { Content = "Installationshilfe" };
        var officialDownloads = new Button { Content = "Offizielle LibreOffice-Downloads" };
        var portableHelp = new Button { Content = "Portable-Version-Hinweise" };
        AutomationProperties.SetName(installationHelp, "LibreOffice-Installationshilfe");
        AutomationProperties.SetName(officialDownloads, "Offizielle LibreOffice-Downloads öffnen");
        AutomationProperties.SetName(portableHelp, "Hinweise zu portablen LibreOffice-Versionen");
        file.Click += async (_, _) => await ChooseSource(false);
        folder.Click += async (_, _) => await ChooseSource(true);
        destination.Click += async (_, _) =>
        {
            var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Zielordner auswählen" });
            if (result.Count > 0)
            {
                var path = result[0].TryGetLocalPath();
                if (path is null) _status.Text = "Fehler: Bitte einen lokalen Zielordner auswählen.";
                else _destination.Text = path;
            }
        };
        chooseSoffice.Click += async (_, _) => await ChooseLibreOffice(false);
        chooseSofficeFolder.Click += async (_, _) => await ChooseLibreOffice(true);
        search.Click += (_, _) =>
        {
            _soffice = null;
            RefreshProviders();
            _status.Text = "Automatische Suche abgeschlossen. " + _libreOfficeInfo.Text;
        };
        installationHelp.Click += (_, _) => ShowInformation(
            "LibreOffice installieren",
            "Für den LibreOffice-Anbieter wird eine lokale LibreOffice-Installation mit Visio-Import benötigt.\n\n"
            + "1. Öffnen Sie die offizielle Download-Seite und wählen Sie Ihr Betriebssystem.\n"
            + "2. Installieren Sie LibreOffice selbst und starten Sie diese Anwendung anschließend neu oder wählen Sie „Automatisch suchen“.\n"
            + "3. Falls die Installation nicht gefunden wird, wählen Sie die Datei soffice/soffice.exe oder den Installationsordner manuell aus.\n\n"
            + "Es erfolgen keine automatischen Downloads oder Installationen.");
        officialDownloads.Click += (_, _) => OpenOfficialDownloads();
        portableHelp.Click += (_, _) => ShowInformation(
            "Portable LibreOffice-Versionen",
            "Eine vorhandene portable Installation kann manuell ausgewählt werden. Wählen Sie entweder soffice/soffice.exe "
            + "oder den Portable-Ordner. Automatisch gesucht werden außerdem die unterstützten Portable-Unterordner neben der Anwendung "
            + "(LibreOfficePortable/App/libreoffice/program) und ein „libreoffice/program“-Unterordner.\n\n"
            + "Portable-Pakete werden nicht heruntergeladen oder installiert. Prüfen Sie die Bezugsquelle selbst; eine portable "
            + "Distribution kann zusätzliche Dateien oder einen Starter benötigen.");
        _provider.SelectionChanged += (_, _) => ShowProvider();
        _start.Click += async (_, _) => await ConvertAsync();
        _openReport.Click += (_, _) => OpenReport();

        _inputs.Children.Add(Heading("1. Quelle"));
        _inputs.Children.Add(Text("Eine VSD-Datei oder einen Ordner auswählen. Ordner werden einschließlich Unterordner verarbeitet."));
        _inputs.Children.Add(_source);
        _inputs.Children.Add(Row(file, folder));
        _inputs.Children.Add(Heading("2. Ziel"));
        _inputs.Children.Add(Text("Vorhandene VSDX-Dateien werden nicht überschrieben, sondern übersprungen."));
        _inputs.Children.Add(_destination);
        _inputs.Children.Add(destination);
        _inputs.Children.Add(Heading("3. Konvertierungsanbieter"));
        _inputs.Children.Add(_provider);
        _inputs.Children.Add(_providerInfo);
        _inputs.Children.Add(_libreOfficeInfo);
        _inputs.Children.Add(Row(search, chooseSoffice, chooseSofficeFolder));
        _libreOfficeHelp.Children.Add(Row(installationHelp, officialDownloads, portableHelp));
        _inputs.Children.Add(_libreOfficeHelp);
        _inputs.Children.Add(_start);

        var body = new StackPanel { Margin = new Thickness(24), Spacing = 12 };
        body.Children.Add(new TextBlock { Text = "VSD zu VSDX", FontSize = 26, FontWeight = FontWeight.SemiBold });
        body.Children.Add(Text("Testversion: Konvertierungstreue und Öffnung in Visio sind nicht nachgewiesen. Bitte Ergebnisse prüfen."));
        body.Children.Add(Text("Darstellung"));
        body.Children.Add(Row(theme, mode));
        body.Children.Add(_inputs);
        body.Children.Add(Heading("Ergebnis"));
        body.Children.Add(_status);
        body.Children.Add(_details);
        body.Children.Add(_openReport);
        Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        _status.Text = "Bereit.";
        Closing += (_, e) => { if (_running) e.Cancel = true; };
        RefreshProviders();
    }

    private static TextBlock Text(string text = "") => new() { Text = text, TextWrapping = TextWrapping.Wrap };
    private static TextBlock Heading(string text) => new() { Text = text, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
    private static WrapPanel Row(params Control[] controls)
    {
        var row = new WrapPanel();
        foreach (var control in controls)
        {
            control.Margin = new Thickness(0, 0, 8, 8);
            row.Children.Add(control);
        }
        return row;
    }

    private async Task ChooseSource(bool folder)
    {
        string? path;
        bool selected;
        if (folder)
        {
            var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Quellordner auswählen" });
            selected = result.Count > 0;
            path = result.FirstOrDefault()?.TryGetLocalPath();
        }
        else
        {
            var result = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "VSD-Datei auswählen",
                FileTypeFilter = [new FilePickerFileType("Visio-Zeichnungen") { Patterns = ["*.vsd"] }],
            });
            selected = result.Count > 0;
            path = result.FirstOrDefault()?.TryGetLocalPath();
        }
        if (path is not null) { _source.Text = path; _folder = folder; }
        else if (selected) _status.Text = "Fehler: Bitte eine lokale Quelle auswählen.";
    }

    private async Task ChooseLibreOffice(bool folder)
    {
        string? path;
        bool selected;
        if (folder)
        {
            var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "LibreOffice-Installationsordner auswählen" });
            selected = result.Count > 0;
            path = result.FirstOrDefault()?.TryGetLocalPath();
        }
        else
        {
            var result = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "LibreOffice: soffice auswählen" });
            selected = result.Count > 0;
            path = result.FirstOrDefault()?.TryGetLocalPath();
        }
        if (path is null)
        {
            if (selected) _status.Text = "Fehler: Bitte eine lokale LibreOffice-Installation auswählen.";
            return;
        }
        var executable = GuiConversion.FindSelectedLibreOffice(path);
        if (executable is null)
        {
            _status.Text = "Fehler: In der Auswahl wurde keine soffice-Datei gefunden. Die bisherige Auswahl bleibt erhalten.";
            return;
        }
        _soffice = executable;
        RefreshProviders();
        _status.Text = "LibreOffice-Auswahl übernommen.";
    }

    private void RefreshProviders()
    {
        var messages = new List<string>();
        using var log = new LoggerConfiguration().MinimumLevel.Warning().WriteTo.Sink(new MessageSink(messages)).CreateLogger();
        var registry = AppHost.CreateRegistry(log, _soffice);
        try
        {
            var providers = registry.Providers.OrderByDescending(p => p.Priority)
                .Select(p => new ProviderItem(p.Id, p.DisplayName, p.CheckAvailability())).ToList();
            _provider.ItemsSource = providers;
            _provider.SelectedIndex = providers.FindIndex(p => p.Availability.IsAvailable);
            var lo = providers.FirstOrDefault(p => p.Id == "libreoffice");
            _libreOfficeInfo.Text = lo?.Availability.IsAvailable == true
                ? "LibreOffice gefunden: " + lo.Availability.Detail
                : "LibreOffice: nicht gefunden. Der LibreOffice-Anbieter ist derzeit nicht verfügbar. Sie können eine bestehende Installation suchen oder selbst auswählen.";
            _libreOfficeHelp.IsVisible = lo?.Availability.IsAvailable != true;
            if (messages.Count > 0)
                _libreOfficeInfo.Text += "\nHinweise zu Plugins:\n" + string.Join("\n", messages);
            ShowProvider();
        }
        finally { AppHost.DisposeProviders(registry); }
    }

    private void ShowInformation(string title, string message)
    {
        var text = Text(message);
        var close = new Button { Content = "Schließen", HorizontalAlignment = HorizontalAlignment.Right };
        var dialog = new Window
        {
            Title = title,
            Width = 560,
            SizeToContent = SizeToContent.Height,
            MinWidth = 320,
            Content = new StackPanel { Margin = new Thickness(20), Spacing = 16, Children = { text, close } },
        };
        close.Click += (_, _) => dialog.Close();
        dialog.Show(this);
    }

    private void OpenOfficialDownloads()
    {
        const string url = "https://www.libreoffice.org/download/download-libreoffice/";
        try
        {
            if (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }) is null)
                _status.Text = "Fehler: Der Browser konnte nicht für die offizielle Download-Seite geöffnet werden.";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            _status.Text = "Fehler beim Öffnen der offiziellen Download-Seite: " + ex.Message;
        }
    }

    private void ShowProvider()
    {
        _providerInfo.Text = _provider.SelectedItem is ProviderItem p
            ? $"{p.Name}: {(p.Availability.IsAvailable ? "verfügbar" : "nicht verfügbar")} – {p.Availability.Detail}"
            : "Kein verfügbarer Anbieter ausgewählt.";
    }

    private async Task ConvertAsync()
    {
        if (_provider.SelectedItem is not ProviderItem { Availability.IsAvailable: true } selected)
        {
            _status.Text = "Fehler: Bitte einen verfügbaren Anbieter auswählen.";
            return;
        }
        _running = true;
        _inputs.IsEnabled = false;
        _openReport.IsEnabled = false;
        _reportPath = null;
        _details.Text = "";
        _status.Text = "Konvertierung läuft …";
        var source = _source.Text ?? "";
        var destination = _destination.Text ?? "";
        var folder = _folder;
        var soffice = _soffice;
        var runNumber = ++_runNumber;
        using var log = AppHost.CreateLogger(new LoggingOptions { Console = false });
        try
        {
            var progress = new Progress<BatchProgress>(p =>
            {
                if (_running && _runNumber == runNumber)
                    _status.Text = $"Konvertierung läuft: {p.Completed} von {p.Total} verarbeitet.";
            });
            var (report, path, reportError) = await Task.Run(() => GuiConversion.RunAsync(
                source, folder, destination, soffice, selected.Id, log, progress));
            _reportPath = path;
            _openReport.IsEnabled = path is not null;
            _status.Text = reportError is not null ? "Fehler: Der Bericht konnte nicht geschrieben werden: " + reportError
                : report.Failed > 0 ? "Fehler: Mindestens eine Datei konnte nicht konvertiert werden."
                : report.SucceededWithWarnings > 0 || report.Skipped > 0 ? "Warnung: Konvertierung mit Warnungen oder übersprungenen Dateien abgeschlossen."
                : "Erfolg: Alle Dateien wurden konvertiert.";
            _details.Text = $"Konvertiert: {report.Succeeded}, Warnungen: {report.SucceededWithWarnings}, Fehler: {report.Failed}, übersprungen: {report.Skipped}\nBericht: {path ?? "nicht verfügbar"}\n\n"
                + string.Join("\n\n", report.Results.Select(r =>
                    $"{r.SourcePath}\n{r.Status}: {r.ErrorMessage}\n{string.Join("\n", r.Warnings)}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or ProviderResolutionException or InvalidOperationException)
        {
            _status.Text = "Fehler: " + ex.Message;
            _details.Text = "Falls die Konvertierung bereits begonnen hat, prüfen Sie den Zielordner. Ein Bericht konnte möglicherweise nicht geschrieben werden.";
        }
        finally { _running = false; _inputs.IsEnabled = true; }
    }

    private void OpenReport()
    {
        if (_reportPath is null) return;
        try
        {
            var report = new TextBox
            {
                Text = File.ReadAllText(_reportPath),
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12),
            };
            AutomationProperties.SetName(report, "Konvertierungsbericht");
            ScrollViewer.SetVerticalScrollBarVisibility(report, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
            new Window
            {
                Title = "Konvertierungsbericht",
                Width = 800,
                Height = 600,
                MinWidth = 350,
                MinHeight = 250,
                Content = report,
            }.Show(this);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            _status.Text = "Fehler beim Öffnen des Berichts: " + ex.Message;
        }
    }

    private sealed record ProviderItem(string Id, string Name, ProviderAvailability Availability)
    {
        public override string ToString() => $"{Name} ({(Availability.IsAvailable ? "verfügbar" : "nicht verfügbar")})";
    }

    private sealed class MessageSink(List<string> messages) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => messages.Add(logEvent.RenderMessage());
    }
}
