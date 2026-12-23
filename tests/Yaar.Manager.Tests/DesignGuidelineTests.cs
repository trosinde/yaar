using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Night Ops UI guideline (decision 65, docs/design/ui-guideline.md section 8): every screen of the manager
/// follows the design tokens of docs/design/tokens.json. Runs in every pull request; a screen that breaks the
/// guideline fails the build. Reads files only, so it needs no window.</summary>
public sealed partial class DesignGuidelineTests
{
    private static readonly string[] _colorProperties =
    [
        "Background", "Foreground", "BorderBrush", "Fill", "Stroke", "CaretBrush", "Color", "SelectionBrush",
        "OpacityMask", "TextElement.Foreground", "TextElement.Background",
    ];

    private static readonly string[] _allowedColorLiterals = ["Transparent", "{x:Null}"];

    private static readonly string _root = RepositoryRoot();

    private static readonly string _manager = Path.Join(_root, "src", "Yaar.Manager");

    private static readonly JsonElement _tokens = LoadTokens();

    private static readonly string _guideline = File.ReadAllText(Path.Join(_root, "docs", "design", "ui-guideline.md"));

    /// <summary>Every XAML file of the manager except the colour dictionary itself, by path below src/Yaar.Manager.</summary>
    public static TheoryData<string> Screens
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var file in XamlFiles().Where(f => f != "Themes/Dark.xaml"))
            {
                data.Add(file);
            }

            return data;
        }
    }

    [Fact]
    public void Dark_theme_holds_exactly_the_colours_of_the_tokens()
    {
        var theme = Load("Themes/Dark.xaml").Descendants()
            .Where(e => e.Name.LocalName == "SolidColorBrush")
            .ToDictionary(e => Key(e) ?? "", e => (string?)e.Attribute("Color") ?? "", StringComparer.Ordinal);
        var tokens = _tokens.GetProperty("colors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal);

        var problems = new List<string>();
        foreach (var (key, value) in tokens)
        {
            if (!theme.TryGetValue(key, out var actual))
            {
                problems.Add($"{key}: missing in Themes/Dark.xaml");
            }
            else if (!string.Equals(actual, value, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"{key}: {actual} in Themes/Dark.xaml, {value} in tokens.json");
            }
        }

        problems.AddRange(theme.Keys.Where(k => !tokens.ContainsKey(k)).Select(k => $"{k}: in Themes/Dark.xaml but not a token"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Styles_define_the_fonts_of_the_tokens()
    {
        var fonts = Load("Themes/Styles.xaml").Descendants()
            .Where(e => e.Name.LocalName == "FontFamily" && Key(e) is not null)
            .ToDictionary(e => Key(e)!, e => e.Value.Trim(), StringComparer.Ordinal);

        foreach (var token in _tokens.GetProperty("fonts").EnumerateObject())
        {
            Assert.True(fonts.TryGetValue(token.Name, out var actual), $"{token.Name} is not defined in Themes/Styles.xaml");
            Assert.Equal(token.Value.GetString(), actual);
        }
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void Screen_follows_the_guideline(string file)
    {
        var document = Load(file);
        var sizes = Numbers("fontSizes");
        var radii = Numbers("radii");
        var problems = new List<string>();

        foreach (var element in document.Descendants())
        {
            var line = ((IXmlLineInfo)element).LineNumber;
            foreach (var (property, value) in Assignments(element))
            {
                var where = string.Create(CultureInfo.InvariantCulture, $"line {line}: {property}=\"{value}\"");
                if (value.StartsWith('{'))
                {
                    continue;
                }

                if (HexColor().IsMatch(value) || (IsColorProperty(property) && !_allowedColorLiterals.Contains(value, StringComparer.Ordinal)))
                {
                    problems.Add($"{where} – colour literal; use a token brush (DynamicResource)");
                }
                else if (EndsWith(property, "FontFamily"))
                {
                    problems.Add($"{where} – font name; use UiFont, HeadingFont, MonoFont or IconFont");
                }
                else if (EndsWith(property, "FontSize") && !InScale(value, sizes))
                {
                    problems.Add($"{where} – font size not in {string.Join(" · ", sizes)}");
                }
                else if (property == "CornerRadius" && !value.Split(',').All(part => InScale(part, radii)))
                {
                    problems.Add($"{where} – corner radius not in {string.Join(" · ", radii)}");
                }
            }
        }

        var text = File.ReadAllText(Path.Join(_manager, file));
        if (text.EnumerateRunes().Any(r => r.Value >= 0x1F000 && r.Value <= 0x1FAFF))
        {
            problems.Add("emoji in the XAML; use IconFont glyphs");
        }

        Assert.True(problems.Count == 0, $"{file} breaks the UI guideline:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }

    /// <summary>Controls whose Windows template paints light surfaces whatever Background says (owner test 19.12.2026:
    /// white drop-downs, tabs and date pickers with light text).</summary>
    private static readonly string[] _windowsControls =
    [
        "Calendar", "CheckBox", "ComboBox", "ContextMenu", "DatePicker", "Expander", "GroupBox", "ListBox", "ListView", "Menu", "PasswordBox",
        "ProgressBar", "RadioButton", "RichTextBox", "ScrollBar", "Slider", "StatusBar", "TabControl", "TextBox", "ToggleButton", "ToolBar", "ToolTip", "TreeView",
    ];

    [Fact]
    public void Every_standard_control_has_a_night_ops_template()
    {
        var styled = new[] { "Themes/Styles.xaml", "Themes/Controls.xaml" }
            .SelectMany(f => Load(f).Root!.Elements())
            .Where(e => e.Name.LocalName == "Style" && Key(e) is null
                && e.Elements().Any(s => s.Name.LocalName == "Setter" && (string?)s.Attribute("Property") == "Template"))
            .Select(e => ((string?)e.Attribute("TargetType") ?? "").Replace("{x:Type ", "", StringComparison.Ordinal).TrimEnd('}'))
            .ToHashSet(StringComparer.Ordinal);

        // Scroll bars and tooltips come with other controls and with ToolTip="…", so they are always needed.
        var used = XamlFiles().Where(f => !f.StartsWith("Themes/", StringComparison.Ordinal))
            .SelectMany(f => Load(f).Descendants().Select(e => (File: f, Control: e.Name.LocalName)))
            .Where(u => _windowsControls.Contains(u.Control, StringComparer.Ordinal))
            .Concat([(File: "every page", Control: "ScrollBar"), (File: "every page", Control: "ToolTip")]);

        var missing = used.Where(u => !styled.Contains(u.Control)).Select(u => $"{u.Control} ({u.File})").Distinct(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "Standard controls in the light Windows look; give them a template in Themes/Controls.xaml: " + string.Join(", ", missing));
    }

    /// <summary>The pairs under "contrast" in tokens.json: 4.5 : 1 for text, 3 : 1 for marks and input frames (WCAG 2.1).
    /// Owner test 19.12.2026: the status pills could hardly be told from the page.</summary>
    [Fact]
    public void Contrast_of_the_tokens_is_high_enough()
    {
        var colors = _tokens.GetProperty("colors");
        var problems = new List<string>();
        foreach (var pair in _tokens.GetProperty("contrast").EnumerateArray())
        {
            var (text, on, min) = (pair.GetProperty("text").GetString()!, pair.GetProperty("on").GetString()!, pair.GetProperty("min").GetDouble());
            var (a, b) = (Luminance(colors.GetProperty(text).GetString()!), Luminance(colors.GetProperty(on).GetString()!));
            var ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            if (ratio < min)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{text} on {on}: {ratio:0.0} : 1, at least {min}"));
            }
        }

        Assert.True(problems.Count == 0, "Contrast too low in docs/design/tokens.json: " + string.Join("; ", problems));
    }

    /// <summary>The syntax colours of AvalonEdit are made for white paper; on the marked line, the lightest ground of the code, they
    /// must be as readable as text (owner request 19.12.2026).</summary>
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 0, 255)]
    [InlineData(0, 0, 139)]
    [InlineData(0, 128, 0)]
    [InlineData(139, 0, 0)]
    [InlineData(25, 25, 112)]
    [InlineData(128, 128, 128)]
    [InlineData(255, 0, 255)]
    public void Syntax_colours_are_readable_on_code_and_marked_line(int r, int g, int b)
    {
        var (code, marked) = (Token("CodeBgBrush"), Token("RedBgBrush"));
        var shown = Contrast.Readable(new Rgb((byte)r, (byte)g, (byte)b), Contrast.Lighter(code, marked));

        Assert.True(Contrast.Ratio(shown, code) >= Contrast.Text, $"{shown} on code");
        Assert.True(Contrast.Ratio(shown, marked) >= Contrast.Text, $"{shown} on the marked line");
    }

    /// <summary>Every colour of text must be measured on every surface a view can put it on, so a new colour cannot slip through.</summary>
    [Fact]
    public void Contrast_list_covers_text_on_every_surface()
    {
        var pairs = _tokens.GetProperty("contrast").EnumerateArray().Select(p => (p.GetProperty("text").GetString(), p.GetProperty("on").GetString())).ToHashSet();
        string[] surfaces =
        [
            "ContentBgBrush", "WindowBgBrush", "CardBgBrush", "ButtonBgBrush", "ButtonHoverBrush", "NavSelectedBrush", "NavHoverBrush", "InputBgBrush",
            "CodeBgBrush", "InfoBgBrush",
        ];
        var missing = _tokens.GetProperty("colors").EnumerateObject().Select(c => c.Name)
            .Where(n => n.EndsWith("TextBrush", StringComparison.Ordinal) || n.EndsWith("FgBrush", StringComparison.Ordinal) || n == "AccentBrush")
            .SelectMany(text => surfaces.Where(on => !pairs.Contains((text, on))).Select(on => $"{text} on {on}"))
            .ToList();

        Assert.True(missing.Count == 0, "Not measured in tokens.json: " + string.Join(", ", missing));
    }

    private static Rgb Token(string key)
    {
        var digits = _tokens.GetProperty("colors").GetProperty(key).GetString()!.TrimStart('#');
        byte At(int i) => byte.Parse(digits.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgb(At(0), At(2), At(4));
    }

    private static double Luminance(string hex)
    {
        var digits = hex.TrimStart('#');
        double Channel(int at)
        {
            var value = int.Parse(digits.AsSpan(digits.Length - 6 + at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(0)) + (0.7152 * Channel(2)) + (0.0722 * Channel(4));
    }

    [Fact]
    public void Status_and_severity_are_shown_in_colour_in_tables()
    {
        var problems = XamlFiles()
            .SelectMany(f => Load(f).Descendants().Where(e => e.Name.LocalName == "DataGridTextColumn"
                    && PlainMark().IsMatch((string?)e.Attribute("Binding") ?? ""))
                .Select(e => string.Create(CultureInfo.InvariantCulture, $"{f} line {((IXmlLineInfo)e).LineNumber}")))
            .ToList();

        Assert.True(problems.Count == 0, "Use StatusPill or SeverityMark (Views/Marks.cs) instead of plain text: " + string.Join(", ", problems));
    }

    /// <summary>Back stands once, in the window, and names the page before (change add-back-navigation, D9). An exception needs a line in
    /// section 6 of the guideline: file, text and reason; one that no view uses any more fails.</summary>
    [Fact]
    public void No_view_has_a_fixed_way_back()
    {
        var allowed = BackException().Matches(_guideline).Select(m => (File: m.Groups[1].Value, Text: m.Groups[2].Value)).ToList();
        var used = new HashSet<(string, string)>();
        var problems = new List<string>();
        foreach (var file in XamlFiles())
        {
            foreach (var element in XDocument.Load(Path.Join(_manager, file), LoadOptions.SetLineInfo).Descendants())
            {
                var texts = element.Attributes().Where(a => a.Name.LocalName is "Content" or "Text" or "Header").Select(a => a.Value)
                    .Concat(element.Nodes().OfType<XText>().Select(t => t.Value.Trim()));
                foreach (var text in texts.Where(t => FixedBack().IsMatch(t)))
                {
                    if (allowed.Contains((file, text)))
                    {
                        used.Add((file, text));
                    }
                    else
                    {
                        problems.Add($"{file}:{((IXmlLineInfo)element).LineNumber}: \"{text}\" leads back to a fixed page; the window has one Back for all pages");
                    }
                }
            }
        }

        problems.AddRange(allowed.Where(a => !used.Contains(a)).Select(a => $"ui-guideline.md: the exception \"{a.Text}\" in {a.File} is not used any more"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Change add-reference-links, D7 stage 1: what shows the id of a rule or the number of a pull request is a link. Stage 2, on the
    /// rendered pages, is <c>tools/Screenshots --check-links</c>; it also sees ids inside a composed text.</summary>
    [Fact]
    public void Ids_of_rules_and_pull_requests_are_shown_by_the_link_controls_only()
    {
        var allowed = PlainReference().Matches(_guideline).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var file in XamlFiles())
        {
            var root = XDocument.Load(Path.Join(_manager, file), LoadOptions.SetLineInfo).Root!;
            problems.AddRange(PlainIds(root, allowed, used).Select(p => file + ":" + p));
        }

        problems.AddRange(allowed.Except(used).Select(k => $"ui-guideline.md: the plain reference `{k}` is not used any more"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_check_of_the_links_finds_a_plain_id()
    {
        static List<string> Check(string xaml) => [.. PlainIds(XDocument.Parse(xaml, LoadOptions.SetLineInfo).Root!, ["title"], [])];

        Assert.Equal(["1: Binding=\"{Binding RuleId}\" is a plain id, use RuleLink or PullRequestLink"], Check("""<DataGridTextColumn Binding="{Binding RuleId}" />"""));
        Assert.Single(Check("""<TextBlock><Run Text="{Binding Selected.Row.RuleId, Mode=OneWay}" /></TextBlock>"""));
        Assert.Single(Check("""<Button Content="{Binding PullRequest, StringFormat=#{0}}" />"""));
        Assert.Single(Check("""<TextBlock xmlns:v="v" v:Reference.Plain="because" Text="{Binding RuleId}" />"""));
        Assert.Empty(Check("""<TextBlock xmlns:v="v" v:Reference.Plain="title"><Run Text="{Binding RuleId}" /></TextBlock>"""));
        Assert.Empty(Check("""<v:RuleLink xmlns:v="v" RuleId="{Binding RuleId}" Text="{Binding Label}" />"""));
        Assert.Empty(Check("""<DataGridTextColumn Header="Reviewed PRs" Binding="{Binding PullRequests}" SortMemberPath="RuleId" />"""));
    }

    /// <summary>Attributes that put a value on the screen.</summary>
    private static readonly string[] _shown = ["Text", "Content", "Binding", "Header", "Marks.Text", "Marks.Overview"];

    /// <summary>Bindings whose last part is one of these show an id. A new name for an id is added here.</summary>
    private static readonly string[] _ids = ["RuleId", "Rule", "Row.Id", "Rule.Id", "CoveredBy", "PullRequest", "PullRequestId"];

    private static IEnumerable<string> PlainIds(XElement root, HashSet<string> allowed, HashSet<string> used)
    {
        foreach (var element in root.DescendantsAndSelf().Where(e => e.Name.LocalName is not ("RuleLink" or "PullRequestLink")))
        {
            foreach (var attribute in element.Attributes().Where(a => _shown.Contains(a.Name.LocalName) && PathOf(a.Value) is { } path && _ids.Any(id => path == id || path.EndsWith("." + id, StringComparison.Ordinal))))
            {
                var key = element.AncestorsAndSelf().Select(e => e.Attributes().FirstOrDefault(a => a.Name.LocalName == "Reference.Plain")?.Value).FirstOrDefault(v => v is not null);
                if (key is not null && allowed.Contains(key))
                {
                    used.Add(key);
                }
                else
                {
                    yield return $"{((IXmlLineInfo)element).LineNumber}: {attribute.Name.LocalName}=\"{attribute.Value}\" is a plain id, use RuleLink or PullRequestLink";
                }
            }
        }
    }

    private static string? PathOf(string value) => BindingPath().Match(value) is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"^\{Binding (?:Path=)?([\w.]+)")]
    private static partial Regex BindingPath();

    [GeneratedRegex("^- Plain reference `([^`]+)` – .+$", RegexOptions.Multiline)]
    private static partial Regex PlainReference();

    [GeneratedRegex("^(←|‹ Back|Back$|Back to )")]
    private static partial Regex FixedBack();

    [GeneratedRegex("^- Back exception: `([^`]+)` \"([^\"]+)\" – .+$", RegexOptions.Multiline)]
    private static partial Regex BackException();

    /// <summary>An icon without a drawing would be an empty cell: every state of "Shared" has one (change tidy-pull-request-list).</summary>
    [Fact]
    public void Every_state_of_the_column_shared_has_an_icon()
    {
        var states = Load("Views/PullRequestsPageView.xaml").Descendants()
            .Where(e => e.Name.LocalName == "DataTrigger" && (string?)e.Attribute("Binding") == "{Binding Shared}")
            .Select(e => (string?)e.Attribute("Value"));

        Assert.Equal(new[] { "shared", "waiting", "from a colleague", "only here", "–" }, states);
    }

    [Fact]
    public void Column_headers_can_hold_controls()
    {
        var header = Load("Themes/Styles.xaml").Descendants().Single(e => e.Name.LocalName == "Style" && (string?)e.Attribute("TargetType") == "DataGridColumnHeader");
        Assert.Contains(header.Descendants(), e => e.Name.LocalName == "ContentPresenter" && (string?)e.Attribute("Content") == "{Binding}");
    }

    [Fact]
    public void Tables_have_no_fixed_height()
    {
        var problems = XamlFiles()
            .SelectMany(f => Load(f).Descendants().Where(e => e.Name.LocalName is "DataGrid" or "GridTable")
                .Where(e => new[] { "Height", "MaxHeight" }.Any(a => (string?)e.Attribute(a) is { } value && !value.StartsWith('{')))
                .Select(e => string.Create(CultureInfo.InvariantCulture, $"{f} line {((IXmlLineInfo)e).LineNumber}")))
            .ToList();

        Assert.True(problems.Count == 0, "A table grows with the page or fills the window (converter Remaining), never a fixed height: " + string.Join(", ", problems));
    }

    [Fact]
    public void Title_bar_takes_the_colours_of_the_window() =>
        Assert.Contains("TitleBar.Apply(this)", File.ReadAllText(Path.Join(_manager, "MainWindow.xaml.cs")), StringComparison.Ordinal);

    [Fact]
    public void Code_behind_and_controls_take_colours_from_the_tokens()
    {
        // Only the tray draws with fixed colours (tray colours of the tokens, checked below).
        var allowed = new[] { "Tray/TrayIcon.cs", "Converters.cs" };
        var problems = Directory.EnumerateFiles(_manager, "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_manager, f).Replace('\\', '/'))
            .Where(f => !f.StartsWith("bin/", StringComparison.Ordinal) && !f.StartsWith("obj/", StringComparison.Ordinal))
            .Where(f => !allowed.Contains(f, StringComparer.Ordinal))
            .SelectMany(f => File.ReadAllLines(Path.Join(_manager, f))
                .Select((text, index) => (File: f, Line: index + 1, Text: text))
                .Where(l => ColorLiteralInCode().IsMatch(l.Text)))
            .Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.File} line {l.Line}: {l.Text.Trim()}"))
            .ToList();

        Assert.True(problems.Count == 0, "Colour literals in code; use a token brush (SetResourceReference or TryFindResource):"
            + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Every_screen_is_listed_in_the_guideline()
    {
        var missing = XamlFiles()
            .Where(f => !f.StartsWith("Themes/", StringComparison.Ordinal) && f != "App.xaml")
            .Where(f => !_guideline.Contains($"`{f}`", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0, "Not in docs/design/ui-guideline.md section 7: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_page_starts_with_a_page_title()
    {
        var pages = ScreenTable()
            .Where(row => row.File.StartsWith("Views/", StringComparison.Ordinal))
            .Where(row => !row.Board.StartsWith("part:", StringComparison.Ordinal) && !row.Board.StartsWith("component:", StringComparison.Ordinal))
            .Select(row => row.File)
            .ToList();

        Assert.NotEmpty(pages);
        var missing = pages.Where(f => !File.ReadAllText(Path.Join(_manager, f)).Contains("{StaticResource PageTitle}", StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, "Pages without PageTitle: " + string.Join(", ", missing));
    }

    [Fact]
    public void Tray_uses_the_tray_colours_of_the_tokens()
    {
        var tray = _tokens.GetProperty("tray");
        var icon = File.ReadAllText(Path.Join(_manager, "Tray", "TrayIcon.cs"));
        var dot = File.ReadAllText(Path.Join(_manager, "Converters.cs"));

        foreach (var name in new[] { "tile", "glyph", "stopped", "attention", "error" })
        {
            Assert.Contains(Bytes(tray.GetProperty(name).GetString()!), icon, StringComparison.Ordinal);
        }

        foreach (var name in new[] { "running", "attention", "error", "stopped" })
        {
            Assert.Contains(Bytes(tray.GetProperty(name).GetString()!), dot, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Screenshots_render_with_the_night_ops_colours()
    {
        var program = File.ReadAllText(Path.Join(_root, "tools", "Screenshots", "Program.cs"));
        Assert.Contains("Themes/Dark.xaml", program, StringComparison.Ordinal);
    }

    private static IEnumerable<(string Property, string Value)> Assignments(XElement element)
    {
        foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
        {
            yield return (attribute.Name.LocalName, attribute.Value.Trim());
        }

        if (element.Name.LocalName == "Setter" && element.Attribute("Property") is { } property && element.Attribute("Value") is { } value)
        {
            yield return (property.Value.Trim(), value.Value.Trim());
        }
    }

    private static bool IsColorProperty(string property) =>
        _colorProperties.Any(p => property == p || property.EndsWith("." + p, StringComparison.Ordinal));

    private static bool EndsWith(string property, string name) => property == name || property.EndsWith("." + name, StringComparison.Ordinal);

    private static bool InScale(string value, IReadOnlyList<double> scale) =>
        double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && scale.Contains(number);

    private static List<double> Numbers(string token) => [.. _tokens.GetProperty(token).EnumerateArray().Select(e => e.GetDouble())];

    /// <summary>"#C6F36B" → "0xC6, 0xF3, 0x6B", as the tray code writes its colours.</summary>
    private static string Bytes(string hex)
    {
        var digits = hex.TrimStart('#');
        var builder = new StringBuilder();
        for (var i = 0; i < digits.Length; i += 2)
        {
            builder.Append(builder.Length > 0 ? ", 0x" : "0x").Append(digits.AsSpan(i, 2));
        }

        return builder.ToString().ToUpperInvariant().Replace("0X", "0x", StringComparison.Ordinal);
    }

    private static string? Key(XElement element) =>
        element.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value;

    private static XDocument Load(string file) => XDocument.Load(Path.Join(_manager, file), LoadOptions.SetLineInfo);

    /// <summary>Rows of the table in section 7 of the guideline: `file` | board.</summary>
    private static IEnumerable<(string File, string Board)> ScreenTable() =>
        ScreenRow().Matches(_guideline).Select(m => (m.Groups["file"].Value, m.Groups["board"].Value.Trim()));

    private static List<string> XamlFiles() =>
    [
        .. Directory.EnumerateFiles(_manager, "*.xaml", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_manager, f).Replace('\\', '/'))
            .Where(f => !f.StartsWith("bin/", StringComparison.Ordinal) && !f.StartsWith("obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];

    private static JsonElement LoadTokens()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Join(_root, "docs", "design", "tokens.json")));
        return document.RootElement.Clone();
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }

    /// <summary>Colour literals in C#: Color.FromRgb/FromArgb with hex numbers, named Colors, Brushes other than
    /// Transparent, or "#RRGGBB" strings.</summary>
    [GeneratedRegex(@"Color\.FromA?Rgb\(\s*0x|\bColors\.[A-Z]|\bBrushes\.(?!Transparent\b)[A-Z]|""#[0-9A-Fa-f]{6,8}""")]
    private static partial Regex ColorLiteralInCode();

    [GeneratedRegex(@"^\{Binding (Row\.)?(Status|Severity)[,}]")]
    private static partial Regex PlainMark();

    [GeneratedRegex("^#[0-9A-Fa-f]{3,8}$")]
    private static partial Regex HexColor();

    [GeneratedRegex(@"^\| `(?<file>[^`]+\.xaml)` \| (?<board>[^|]+)\|", RegexOptions.Multiline)]
    private static partial Regex ScreenRow();
}
