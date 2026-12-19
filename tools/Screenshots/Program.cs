using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Yade.Manager;
using Yade.Manager.Core;
using Yade.Manager.Tray;

namespace Yade.Screenshots;

/// <summary>
/// Renders the real manager views with synthetic data (see <see cref="Fixture"/>) to PNG files:
/// docs/manual/images/*.png for the manual and docs/assets/*.png for the README.
/// Usage: Screenshots.exe [repository root]. Exit code 1 when a view fails to render.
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
        var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        var manual = Path.Join(root, "docs", "manual", "images");
        var assets = Path.Join(root, "docs", "assets");
        Directory.CreateDirectory(manual);
        Directory.CreateDirectory(assets);

        var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var dictionary in new[] { "Themes/Light.xaml", "Themes/Styles.xaml" })
        {
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/YadeManager;component/" + dictionary, UriKind.Absolute),
            });
        }

        // The resources of App.xaml, which the views use by key.
        app.Resources["Visible"] = new VisibleConverter();
        app.Resources["TrayDot"] = new TrayDotConverter();
        app.Resources["EqualsTo"] = new EqualsConverter();
        app.Resources["Scale"] = new ScaleConverter();
        app.Resources["CriticalBrush"] = new SolidColorBrush(Color.FromRgb(0xD9, 0x2D, 0x20));
        app.Resources["MajorBrush"] = new SolidColorBrush(Color.FromRgb(0xEA, 0xB3, 0x08));
        app.Resources["MinorBrush"] = new SolidColorBrush(Color.FromRgb(0x98, 0xA2, 0xB3));
        app.Resources["CleanBrush"] = new SolidColorBrush(Color.FromRgb(0xA6, 0xF4, 0xC5));

        // The pages run on the UI thread; when they are done or fail, the application ends and the failure is printed.
        Task? pages = null;
        app.Startup += (_, _) =>
        {
            pages = RunAsync(manual, assets);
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

    private static async Task RunAsync(string manual, string assets)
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

        using var source = new HwndSource(new HwndSourceParameters("YADE screenshots", Width, Height)
        {
            PositionX = -20000,
            PositionY = -20000,
            WindowStyle = unchecked((int)0x90000000), // WS_POPUP | WS_VISIBLE
            ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW: not in the taskbar
        })
        {
            RootVisual = host,
        };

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

        // First start: the setup assistant.
        vm.ShowSetup();
        await Shot(M("setup.png"));

        // Train: rules, a measurement in the gym, the release.
        vm.Navigate(NavigationMap.Rules);
        await Shot(M("rules.png"));

        vm.Measure(["DEMO-001"]);
        await vm.Measuring;
        var gym = (GymPageViewModel)vm.Page;
        await Shot(M("gym.png"), A("feature-gym.png"));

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

        vm.OpenPullRequests();
        await Shot(M("pull-requests.png"));

        vm.OpenLastRun();
        await Shot(M("last-run.png"));

        vm.OpenToDo();
        await Shot(M("todo.png"), A("hero.png"));

        var todo = (ToDoPageViewModel)vm.Page;
        todo.GoThroughCommand.Execute(null);
        await Shot(M("finding.png"), A("feature-review.png"));

        // Search.
        vm.SearchOpen = true;
        vm.Search.Query = "dispose";
        await Shot(M("search.png"));
        vm.SearchOpen = false;

        // Settings.
        foreach (var (section, file) in new[]
        {
            ("Projects", "settings-projects.png"),
            ("Model sources and key", "settings-models.png"),
            ("Models and prices", "settings-prices.png"),
            ("Automation and posting", "settings-automation.png"),
        })
        {
            vm.OpenSettings(section);
            if (section == "Models and prices" && vm.Page is SettingsViewModel settings)
            {
                await settings.Prices.LoadCommand.ExecuteAsync(null);
            }

            await Shot(M(file));
        }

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

        // Tray menu.
        var tray = new TrayViewModel(vm, new NoAutostart());
        tray.Refresh();
        var menu = new TrayMenuWindow { DataContext = tray, ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = -20000 };
        menu.Show();
        await SettleAsync();
        Save(Framed((FrameworkElement)menu.Content), M("tray.png"));
        menu.Close();
        window.Close();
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
