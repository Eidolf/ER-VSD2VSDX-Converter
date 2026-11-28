using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Vsd2Vsdx.Gui;

public sealed record ThemePalette
{
    public Color Background { get; init; }
    public Color Surface { get; init; }
    public Color SurfaceElevated { get; init; }
    public Color Text { get; init; }
    public Color TextMuted { get; init; }
    public Color TextOnAccent { get; init; }
    public Color Accent { get; init; }
    public Color AccentHover { get; init; }
    public Color AccentActive { get; init; }
    public Color Border { get; init; }
    public Color Focus { get; init; }
    public Color Success { get; init; }
    public Color Warning { get; init; }
    public Color Danger { get; init; }
    public Color Info { get; init; }

    internal void Validate()
    {
        Color[] colors = [Background, Surface, SurfaceElevated, Text, TextMuted, TextOnAccent, Accent,
            AccentHover, AccentActive, Border, Focus, Success, Warning, Danger, Info];
        if (colors.Any(c => c.A != 255))
            throw new ArgumentException("Theme-Farbrollen müssen vollständig und deckend sein.");
        if (new[] { Background, Surface, SurfaceElevated }.Any(surface =>
                Contrast(Text, surface) < 4.5 || Contrast(TextMuted, surface) < 4.5) ||
            new[] { Accent, AccentHover, AccentActive }.Any(accent =>
                Contrast(TextOnAccent, accent) < 4.5 || Contrast(accent, Background) < 3) ||
            new[] { Success, Warning, Danger, Info }.Any(status => Contrast(status, Background) < 4.5) ||
            Contrast(Border, Background) < 3 || Contrast(Focus, Background) < 3)
            throw new ArgumentException("Theme-Farbrollen erfüllen die erforderlichen Kontraste nicht.");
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

    internal ResourceDictionary Resources()
    {
        var resources = new ResourceDictionary();
        void ColorResource(string role, Color color) => resources["er.color." + role] = new SolidColorBrush(color);
        ColorResource("background", Background);
        ColorResource("surface", Surface);
        ColorResource("surfaceElevated", SurfaceElevated);
        ColorResource("text", Text);
        ColorResource("textMuted", TextMuted);
        ColorResource("textOnAccent", TextOnAccent);
        ColorResource("accent", Accent);
        ColorResource("accentHover", AccentHover);
        ColorResource("accentActive", AccentActive);
        ColorResource("border", Border);
        ColorResource("focus", Focus);
        ColorResource("success", Success);
        ColorResource("warning", Warning);
        ColorResource("danger", Danger);
        ColorResource("info", Info);

        resources["AccentButtonBackground"] = resources["er.color.accent"];
        resources["AccentButtonBackgroundPointerOver"] = resources["er.color.accentHover"];
        resources["AccentButtonBackgroundPressed"] = resources["er.color.accentActive"];
        resources["AccentButtonForeground"] = resources["er.color.textOnAccent"];
        resources["AccentButtonForegroundPointerOver"] = resources["er.color.textOnAccent"];
        resources["AccentButtonForegroundPressed"] = resources["er.color.textOnAccent"];
        return resources;
    }
}

public sealed record UiTheme(string Id, string Name, ThemePalette Light, ThemePalette Dark)
{
    public override string ToString() => Name;
}

public sealed class ThemeManager
{
    private readonly Application _app;
    private readonly FluentTheme _fluent;
    private readonly List<UiTheme> _themes = [];
    private readonly ReadOnlyCollection<UiTheme> _readOnlyThemes;
    private ResourceDictionary? _activeResources;

    public ThemeManager(Application app, FluentTheme fluent)
    {
        _app = app;
        _fluent = fluent;
        _readOnlyThemes = _themes.AsReadOnly();
        Register(new UiTheme("standard", "Standard",
            Palette(false, "#175B9B", "#124C83", "#103F6D"),
            Palette(true, "#3578BD", "#3173B6", "#2F72B5")));
        Register(new UiTheme("violet", "Violett",
            Palette(false, "#8B2466", "#762057", "#601A47"),
            Palette(true, "#B94A92", "#B4478E", "#AD4188")));
        Activate("standard");
    }

    public IReadOnlyList<UiTheme> Themes => _readOnlyThemes;
    public string ActiveId { get; private set; } = "";

    public void Register(UiTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        if (string.IsNullOrWhiteSpace(theme.Id) || string.IsNullOrWhiteSpace(theme.Name))
            throw new ArgumentException("Theme-ID und Name müssen angegeben werden.");
        if (_themes.Any(t => t.Id == theme.Id))
            throw new ArgumentException("Theme-ID ist bereits registriert: " + theme.Id);
        ArgumentNullException.ThrowIfNull(theme.Light);
        ArgumentNullException.ThrowIfNull(theme.Dark);
        theme.Light.Validate();
        theme.Dark.Validate();
        _themes.Add(theme);
    }

    public void Activate(string id)
    {
        var theme = _themes.FirstOrDefault(t => t.Id == id)
            ?? throw new ArgumentException("Unbekanntes Theme: " + id);
        var resources = new ResourceDictionary();
        resources.ThemeDictionaries.Add(ThemeVariant.Light, theme.Light.Resources());
        resources.ThemeDictionaries.Add(ThemeVariant.Dark, theme.Dark.Resources());
        resources["er.font.family"] = FontFamily.Default;
        resources["er.font.sizeBody"] = 14d;
        resources["er.font.sizeHeading"] = 18d;
        resources["er.font.lineHeight"] = 1.4d;
        resources["er.space.small"] = 8d;
        resources["er.space.medium"] = 12d;
        resources["er.space.large"] = 24d;
        resources["er.radius.control"] = new CornerRadius(4);
        resources["er.radius.surface"] = new CornerRadius(4);
        resources["er.shadow.surface"] = new BoxShadows();
        resources["er.motion.duration"] = TimeSpan.Zero;
        resources["er.motion.easing"] = new LinearEasing();

        if (_activeResources is null)
            _app.Resources.MergedDictionaries.Add(resources);
        else
        {
            var index = _app.Resources.MergedDictionaries.IndexOf(_activeResources);
            _app.Resources.MergedDictionaries[index] = resources;
        }
        _activeResources = resources;
        SetFluentAccent(ThemeVariant.Light, theme.Light.Accent);
        SetFluentAccent(ThemeVariant.Dark, theme.Dark.Accent);
        ActiveId = theme.Id;
    }

    private void SetFluentAccent(ThemeVariant variant, Color color)
    {
        if (_fluent.Palettes.TryGetValue(variant, out var palette))
            palette.Accent = color;
        else
            _fluent.Palettes.Add(variant, new ColorPaletteResources { Accent = color });
    }

    private static ThemePalette Palette(bool dark, string accent, string hover, string active)
    {
        Color C(string value) => Color.Parse(value);
        return new ThemePalette
        {
            Background = C(dark ? "#17191C" : "#FAFBFC"),
            Surface = C(dark ? "#22252A" : "#FFFFFF"),
            SurfaceElevated = C(dark ? "#2B2F35" : "#F2F4F7"),
            Text = C(dark ? "#F5F6F7" : "#17212A"),
            TextMuted = C(dark ? "#C9CDD2" : "#4A5660"),
            TextOnAccent = C("#FFFFFF"),
            Accent = C(accent),
            AccentHover = C(hover),
            AccentActive = C(active),
            Border = C(dark ? "#AAB1BA" : "#59656F"),
            Focus = C(dark ? "#A8D4FF" : "#004A87"),
            Success = C(dark ? "#91D6A5" : "#176434"),
            Warning = C(dark ? "#FFCA78" : "#795000"),
            Danger = C(dark ? "#FFB4AB" : "#A31F20"),
            Info = C(dark ? "#A8D4FF" : "#004A87"),
        };
    }
}
