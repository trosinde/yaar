using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Yaar.Manager;
using Yaar.Manager.Core;
using Yaar.Manager.Tray;

namespace Yaar.Screenshots;

/// <summary>
/// Renders the real manager views with synthetic data (see <see cref="Fixture"/>) to PNG files:
/// docs/manual/images/*.png for the manual and docs/assets/*.png for the README; artifacts/controls/*.png shows what
/// those pictures cannot (open drop-down, calendar, title bar) and is only looked at, never committed.
/// Usage: Screenshots.exe [repository root]. Exit code 1 when a view fails to render. With <c>--check-links</c> no picture is written; every
/// page is checked for ids that are no links (<see cref="LinkCheck"/>).
/// </summary>
public static class Program
{
    /// <summary>Pixels per DIP: 2 gives sharp images on high-density screens; the docs show them at half size.</summary>
    private const double Scale = 2.0;

    private const int Width = 1280;
    private const int Height = 800;

    [STAThread]
    public static int Main(string[] args)
    {
        var links = args.Contains("--check-links");
        var root = Path.GetFullPath(args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal)) ?? ".");
        var manual = Path.Join(root, "docs", "manual", "images");
        var assets = Path.Join(root, "docs", "assets");
        var controls = Path.Join(root, "artifacts", "controls");
        Directory.CreateDirectory(manual);
        Directory.CreateDirectory(controls);
        Directory.CreateDirectory(assets);

        var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var dictionary in new[] { "Themes/Dark.xaml", "Themes/Styles.xaml" })
        {
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/YaarManager;component/" + dictionary, UriKind.Absolute),
            });
        }

        // The resources of App.xaml, which the views use by key.
        app.Resources["Visible"] = new VisibleConverter();
        app.Resources["TrayDot"] = new TrayDotConverter();
        app.Resources["EqualsTo"] = new EqualsConverter();
        app.Resources["Scale"] = new ScaleConverter();
        app.Resources["Remaining"] = new RemainingConverter();

        // The pages run on the UI thread; when they are done or fail, the application ends and the failure is printed.
        Task? pages = null;
        app.Startup += (_, _) =>
        {
            pages = RunAsync(manual, assets, controls, links);
            _ = pages.ContinueWith(
                done => app.Dispatcher.Invoke(() => app.Shutdown(done.IsCompletedSuccessfully ? 0 : 1)), TaskScheduler.Default);
        };
        app.Run();
        if (pages is not { IsCompletedSuccessfully: true })
        {
            Console.Error.WriteLine(pages?.Exception?.ToString() ?? "The pages did not finish.");
            return 1;
        }

        return 0;
    }

    private static async Task RunAsync(string manual, string assets, string controls, bool links)
    {
        using var fx = Fixture.Create(Dispatcher.CurrentDispatcher);
        var updates = new UpdateViewModel(new NoUpdates(), fx.Context.Shell, () => fx.Context.Jobs.Running, jobs: fx.Context.Jobs);
        var vm = new MainViewModel(fx.Context, updates);
        await vm.Picker.Loading;

        // The views come from the real MainWindow, shown in a borderless host of a fixed size: the runner's screen is
        // small, and Windows shrinks a normal window to the screen.
        var window = new MainWindow { DataContext = vm };
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var host = new Border
        {
            Child = content,
            Width = Width,
            Height = Height,
            DataContext = vm,
            Background = window.Background,
            UseLayoutRounding = true,
        };
        TextOptions.SetTextFormattingMode(host, TextFormattingMode.Display);
        TextElement.SetFontFamily(host, window.FontFamily);
        TextElement.SetForeground(host, window.Foreground);
        foreach (var key in window.Resources.Keys)
        {
            host.Resources[key] = window.Resources[key];
        }

        using var source = new HwndSource(new HwndSourceParameters("YAAR screenshots", Width, Height)
        {
            PositionX = -20000,
            PositionY = -20000,
            WindowStyle = unchecked((int)0x90000000), // WS_POPUP | WS_VISIBLE
            ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW: not in the taskbar
        })
        {
            RootVisual = host,
        };

        if (links)
        {
            await LinkCheck.RunAsync(vm, host, fx.Rules, SettleAsync);
            window.Close();
            return;
        }

        async Task Shot(params string[] files)
        {
            if (vm.Page is BusyViewModel busy)
            {
                await busy.Loading;
            }

            await SettleAsync();
            HidePaths(host, fx.Root);
            var png = Render(host);
            foreach (var file in files)
            {
                Save(png, file);
            }
        }

        string M(string name) => Path.Join(manual, name);
        string A(string name) => Path.Join(assets, name);
        string C(string name) => Path.Join(controls, name);

        // First start: the setup assistant.
        vm.ShowSetup();
        await Shot(M("setup.png"));

        // Train: rules, a measurement in the gym, the release.
        vm.Navigate(NavigationMap.Rules);
        await Shot(M("rules.png"));
        foreach (var name in new[] { "Filter Category", "Filter Status", "Filter Level" })
        {
            // The filters were empty twice (19.12.2026); only a real window shows it.
            var filter = Find<ComboBox>(host, name);
            if (filter.SelectedItem as string != "All" || filter.SelectionBoxItem as string != "All")
            {
                throw new InvalidOperationException($"Screenshot: {name} shows '{filter.SelectionBoxItem}', chosen '{filter.SelectedItem}', {filter.Items.Count} entries, view model '{((RulesPageViewModel)vm.Page).Category}'.");
            }
        }

        vm.Measure(["DEMO-001"]);
        await vm.Measuring;
        var gym = (GymPageViewModel)vm.Page;
        await Shot(M("gym.png"), A("feature-gym.png"));

        // The choice of the gym models, open.
        await gym.ModelSettings.OpenCommand.ExecuteAsync(null);
        await Shot(C("gym-models.png"));
        gym.ModelSettings.CancelCommand.Execute(null);

        var measurement = gym.Measurements[0];
        measurement.ReleaseCommand.Execute(null);
        var detail = (RuleDetailViewModel)vm.Page;
        await detail.Loading;
        await WaitAsync(() => detail.Release is not null, "release panel");
        await Shot(M("release.png"));
        await detail.Release!.ReleaseCommand.ExecuteAsync(null);
        await detail.Loading;
        await Shot(M("rule-detail.png"));

        // Review: run, open pull requests, last run, to do, the finding queue.
        vm.OpenRunReview(null, start: true);
        await vm.Reviewing;
        await Shot(M("run-review.png"));

        vm.OpenRunReview(null, start: false);
        await Shot(C("run-review-form.png"));
        var category = Find<ComboBox>(host, "Category");
        category.IsDropDownOpen = true;
        await SettleAsync();
        Save(Framed(PopupOf(category)), C("drop-down.png"));
        category.IsDropDownOpen = false;

        vm.OpenPullRequests();
        await Shot(M("pull-requests.png"));

        vm.OpenLastRun();
        await Shot(M("last-run.png"));

        vm.OpenToDo();
        await Shot(M("todo.png"), A("hero.png"));

        var todo = (ToDoPageViewModel)vm.Page;
        todo.GoThroughCommand.Execute(null);
        await Shot(M("finding.png"), A("feature-review.png"));

        // Coming back to the window reads the projects again; with the real drop-down the finding was gone (19.12.2026).
        var shown = vm.Page;
        vm.Reload();
        await SettleAsync();
        if (!ReferenceEquals(shown, vm.Page) || Find<ComboBox>(host, "Project").SelectedItem is null)
        {
            throw new InvalidOperationException($"Screenshot: after coming back to the window the page is {vm.Page.GetType().Name} instead of the finding.");
        }

        // Choosing a finding moves neither the page nor the list: the row under the mouse jumped away (19.12.2026).
        var queue = (FindingQueueViewModel)vm.Page;
        var list = Find<DataGrid>(host, "Findings");
        var page = PageScroller(list);
        var before = list.TransformToAncestor(host).TransformBounds(new Rect(list.RenderSize));
        foreach (var row in queue.Items.ToList())
        {
            list.SelectedItem = row;
            await SettleAsync();
            var now = list.TransformToAncestor(host).TransformBounds(new Rect(list.RenderSize));
            if (!ReferenceEquals(queue.Selected, row) || now != before || page.ScrollableHeight > 0)
            {
                throw new InvalidOperationException(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"Screenshot: choosing finding {row.Index + 1} moved the list from {before} to {now}, the page scrolls by {page.ScrollableHeight}."));
            }
        }

        // Search, over "To do" as the manual says.
        vm.OpenToDo();
        vm.SearchOpen = true;
        vm.Search.Query = "dispose";
        await Shot(M("search.png"));
        vm.SearchOpen = false;

        // Settings.
        foreach (var (section, file) in new[]
        {
            ("Project", "settings-projects.png"),
            ("Model source", "settings-models.png"),
            ("Models", "settings-prices.png"),
            ("Automation and posting", "settings-automation.png"),
        })
        {
            vm.OpenSettings(section);
            if (section == "Models" && vm.Page is SettingsViewModel settings)
            {
                await settings.Prices.LoadCommand.ExecuteAsync(null);
            }

            await Shot(M(file));
        }

        // OpenCode with a variable: only to look at in a pull request.
        vm.OpenSettings("OpenCode");
        var openCode = ((SettingsViewModel)vm.Page).OpenCode;
        await openCode.Loading;
        await Shot(C("settings-opencode.png"));
        if (Find<ComboBox>(host, "Open with").SelectedItem is null || openCode.Variables.Count != 1)
        {
            throw new InvalidOperationException("Screenshot: Settings › OpenCode shows no way to open OpenCode or no variable.");
        }

        // Export and import, with the preview of a file: only to look at in a pull request.
        vm.OpenSettings(SettingsViewModel.TransferSection);
        var transfer = ((SettingsViewModel)vm.Page).Transfer;
        await Shot(C("settings-export.png"));
        fx.Shell.FileToOpen = fx.SettingsFileOfAnotherComputer("synthetic password 1");
        transfer.ChooseCommand.Execute(null);
        transfer.ImportPassword = "synthetic password 1";
        await transfer.OpenCommand.ExecuteAsync(null);
        await SettleAsync();
        var entries = Find<DataGrid>(host, "Entries of the file");
        entries.BringIntoView();
        await Shot(C("settings-import.png"));
        if (transfer.ImportProblem is not null || entries.Items.Count != 4)
        {
            throw new InvalidOperationException($"Screenshot: the preview of the import shows {entries.Items.Count} entries. {transfer.ImportProblem}");
        }

        transfer.CancelCommand.Execute(null);

        // Reporting.
        vm.ShowArea(Area.Reporting);
        vm.Navigate(NavigationMap.QualityReport);
        var report = (QualityReportViewModel)vm.Page;
        await report.Loading;
        await report.ReviewNewCommand.ExecuteAsync(null);
        await Shot(M("quality-report.png"), A("feature-report.png"));

        vm.Navigate(NavigationMap.Effectiveness);
        await Shot(M("effectiveness.png"));

        vm.Navigate(NavigationMap.Coverage);
        await Shot(M("coverage.png"));
        var from = Find<DatePicker>(host, "From");
        from.IsDropDownOpen = true;
        await SettleAsync();
        Save(Framed(PopupOf(from)), C("calendar.png"));
        from.IsDropDownOpen = false;

        // Tray menu.
        var tray = new TrayViewModel(vm, new NoAutostart());
        tray.Refresh();
        var menu = new TrayMenuWindow { DataContext = tray, ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = -20000 };
        menu.Show();
        await SettleAsync();
        Save(Framed((FrameworkElement)menu.Content), M("tray.png"));
        menu.Close();

        // Without model access the buttons for reviews and training are gone: only to look at in a pull request.
        fx.RemoveKey();
        fx.Context.Access.Refresh();
        vm.OpenToDo();
        await Shot(C("no-model-access.png"));
        vm.ShowArea(Area.Train);
        await Shot(C("no-model-access-rules.png"));

        await TitleBarAsync(window, C("title-bar.png"));
        window.Close();
    }

    /// <summary>The control of a page by its automation name.</summary>
    private static T Find<T>(DependencyObject root, string name)
        where T : DependencyObject
    {
        var open = new Queue<DependencyObject>([root]);
        while (open.TryDequeue(out var node))
        {
            if (node is T found && System.Windows.Automation.AutomationProperties.GetName(node) == name)
            {
                return found;
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                open.Enqueue(VisualTreeHelper.GetChild(node, i));
            }
        }

        throw new InvalidOperationException($"Screenshot: no {typeof(T).Name} '{name}' on the page.");
    }

    /// <summary>The scroll area of the page around an element.</summary>
    private static ScrollViewer PageScroller(DependencyObject element)
    {
        for (var node = VisualTreeHelper.GetParent(element); node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ScrollViewer found)
            {
                return found;
            }
        }

        throw new InvalidOperationException("Screenshot: the element is not on a page.");
    }

    /// <summary>The content of a control's popup, which is a window of its own and not part of the page's picture.</summary>
    private static FrameworkElement PopupOf(Control control) =>
        control.Template.FindName("PART_Popup", control) is System.Windows.Controls.Primitives.Popup { Child: FrameworkElement child }
            ? child
            : throw new InvalidOperationException($"Screenshot: {control.GetType().Name} has no PART_Popup.");

    /// <summary>The title bar is drawn by Windows, so it is copied from the screen; a runner without a desktop only
    /// says so.</summary>
    private static async Task TitleBarAsync(Window window, string file)
    {
        try
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            (window.Left, window.Top, window.Width, window.Height) = (40, 40, 960, 600);
            window.Topmost = true;
            window.Show();
            window.Activate();
            await SettleAsync();
            using var picture = new System.Drawing.Bitmap(960, 120);
            using (var graphics = System.Drawing.Graphics.FromImage(picture))
            {
                graphics.CopyFromScreen(40, 40, 0, 0, picture.Size);
            }

            picture.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine(file);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            Console.WriteLine("Title bar not copied: " + ex.Message);
        }
    }

    /// <summary>Replaces the temporary folder (e.g. C:\Users\runneradmin\AppData\Local\Temp\...) in every text with
    /// <see cref="Fixture.DisplayRoot"/>, plain and JSON-escaped.</summary>
    private static void HidePaths(DependencyObject root, string folder)
    {
        var pairs = new[]
        {
            (folder, Fixture.DisplayRoot),
            (folder.Replace(@"\", @"\\", StringComparison.Ordinal), Fixture.DisplayRoot.Replace(@"\", @"\\", StringComparison.Ordinal)),
            (new Uri(folder).AbsoluteUri, new Uri(Fixture.DisplayRoot).AbsoluteUri),
        };

        string Fix(string text) => pairs.Aggregate(text, (t, p) => t.Replace(p.Item1, p.Item2, StringComparison.OrdinalIgnoreCase));

        void Walk(DependencyObject node)
        {
            if (node is TextBox box && Fix(box.Text) is var boxText && boxText != box.Text)
            {
                box.Text = boxText;
            }
            else if (node is TextBlock block && Fix(block.Text) is var blockText && blockText != block.Text)
            {
                block.Text = blockText;
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                Walk(VisualTreeHelper.GetChild(node, i));
            }
        }

        Walk(root);
        if (root is UIElement element)
        {
            element.UpdateLayout();
        }
    }

    /// <summary>Lets bindings, background loads and layout finish.</summary>
    private static async Task SettleAsync()
    {
        for (var i = 0; i < 10; i++)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(80);
        }
    }

    private static async Task WaitAsync(Func<bool> condition, string what)
    {
        for (var i = 0; i < 100; i++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Screenshot fixture: {what} did not appear.");
    }

    private static RenderTargetBitmap Render(FrameworkElement element)
    {
        element.UpdateLayout();
        var size = new Size(element.ActualWidth, element.ActualHeight);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Background(element), null, new Rect(size));
            dc.DrawRectangle(new VisualBrush(element), null, new Rect(size));
        }

        return Bitmap(visual, size);
    }

    /// <summary>A small window's content with a margin and a thin frame (tray menu).</summary>
    private static RenderTargetBitmap Framed(FrameworkElement element)
    {
        element.UpdateLayout();
        const double pad = 24;
        var size = new Size(pad + element.ActualWidth + pad, pad + element.ActualHeight + pad);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(size));
            var rect = new Rect(pad, pad, element.ActualWidth, element.ActualHeight);
            dc.DrawRectangle(Background(element), FramePen(), rect);
            dc.DrawRectangle(new VisualBrush(element), null, rect);
        }

        return Bitmap(visual, size);
    }

    /// <summary>The thin grey frame around a small window; WPF pens hold no unmanaged resources and are frozen.</summary>
    private static Pen FramePen()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(50, 0, 0, 0)), 1);
        pen.Freeze();
        return pen;
    }

    private static Brush Background(FrameworkElement element) =>
        (element as Control)?.Background ?? (element as Panel)?.Background ?? (element as Border)?.Background
        ?? Window.GetWindow(element)?.Background ?? Brushes.White;

    private static RenderTargetBitmap Bitmap(Visual visual, Size size)
    {
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * Scale), (int)Math.Ceiling(size.Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    private static void Save(RenderTargetBitmap png, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(png));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine($"{path} ({png.PixelWidth}x{png.PixelHeight})");
    }
}

/// <summary>No update source: the manager is up to date.</summary>
internal sealed class NoUpdates : IUpdateSource
{
    public string CurrentVersion => "0.8.0";

    public bool IsInstalled => true;

    public Task<string?> CheckAsync(bool prerelease, CancellationToken cancel) => Task.FromResult<string?>(null);

    public Task ApplyAsync(IProgress<int>? progress, CancellationToken cancel) => Task.CompletedTask;
}
