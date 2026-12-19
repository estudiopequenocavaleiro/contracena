using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PresentationApp.Models;
using PresentationApp.Presentation;
using PresentationApp.Services;
using PresentationApp.ViewModels;
using PresentationApp.Views;

internal static class Program
{
    private static int _checks;

    [STAThread]
    private static void Main()
    {
        var app = new Application();
        app.Resources = (ResourceDictionary)Application.LoadComponent(new Uri("/Contracena;component/Resources/AppResources.xaml", UriKind.Relative));

        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        SettingsService.Initialize(new PresentationApp.Settings.AppSettings());
        var output = Path.GetFullPath(Path.Combine("TestResults", "RenderingChecks"));
        Directory.CreateDirectory(output);
        if (Environment.GetCommandLineArgs().Contains("--auxiliary"))
        {
            NativeCaptureChecks.RunAuxiliary(output);
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--photoshop"))
        {
            NativeCaptureChecks.ProbePhotoshop(output);
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--monitors"))
        {
            var monitors = PresentationApp.Capture.MonitorCatalog.GetMonitors();
            Check(monitors.Count > 0, "At least one physical monitor is available");
            foreach (var monitor in monitors)
            {
                var source = new MonitorSource { DeviceName = monitor.DeviceName };
                var frame = source.CaptureAsync().GetAwaiter().GetResult();
                Check(frame != null && frame.PixelWidth == monitor.Bounds.Width && frame.PixelHeight == monitor.Bounds.Height,
                    "Capture dimensions match the selected physical monitor");
                Check(source.LastCaptureBounds == monitor.Bounds, "Cursor uses the same physical capture bounds");
                Console.WriteLine($"Monitor verified: {monitor.Label}; bounds={monitor.Bounds}");
            }
            Check(PresentationApp.Capture.MonitorCatalog.Resolve("")?.IsPrimary == true, "Legacy source selects primary monitor");
            Check(new MonitorSource { DeviceName = "missing-display" }.CaptureAsync().GetAwaiter().GetResult() == null,
                "Disconnected monitor does not expose a different screen");
            Console.WriteLine($"PASS: {_checks} monitor capture checks.");
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--native"))
        {
            NativeCaptureChecks.Run(output);
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--remote-update") || Environment.GetCommandLineArgs().Contains("--remote-update-download"))
        {
            CheckRemoteUpdateFeed(output, Environment.GetCommandLineArgs().Contains("--remote-update-download"));
            Console.WriteLine($"PASS: {_checks} public update-feed checks.");
            return;
        }

        AppearanceService.Apply();
        InterfaceFeedback.Initialize();
        CheckShortcuts(output);
        CheckUpdateFlow(output);
        CheckCursorMapping();
        CheckAspectRatios();
        CheckTransitions();
        CheckDelayedCapture();
        CheckControls(output);
        CheckSpotlight(output);
        CheckShutdown();
        Console.WriteLine($"PASS: {_checks} rendering and interaction checks. Images: {output}");
    }

    private static void CheckShortcuts(string output)
    {
        var defaults = ShortcutService.Effective(new Dictionary<string, string>());
        Check(defaults.Count == 24 && ShortcutService.Validate(defaults) == null, "All default shortcuts valid and unique");
        Check(defaults["ControlHalfScreen"] == "F3" && defaults["ControlSide"] == "F4",
            "Half-screen and side controls have configurable defaults");
        foreach (var item in ShortcutService.Definitions)
        {
            Check(ShortcutService.TryParse(item.DefaultGesture, out var gesture), "Parse default " + item.Id);
            Check(ShortcutService.FindAction(gesture!.Key, gesture.Modifiers) == item.Id, "Resolve default " + item.Id);
        }
        foreach (var key in new[] { System.Windows.Input.Key.A, System.Windows.Input.Key.Z, System.Windows.Input.Key.D0, System.Windows.Input.Key.D9, System.Windows.Input.Key.NumPad0, System.Windows.Input.Key.NumPad9 })
        {
            var text = ShortcutService.Format(key, System.Windows.Input.ModifierKeys.None);
            Check(ShortcutService.TryParse(text, out var parsed) && parsed!.Key == key && parsed.Modifiers == System.Windows.Input.ModifierKeys.None, "Bare letter/number round trip " + key);
        }
        var assignment = new Dictionary<string, string>(defaults);
        Check(!ShortcutService.Assign(assignment, "Freeze", "S", false, out _) && assignment["Freeze"] == "F" && assignment["Spotlight"] == "S", "Declining reassignment preserves both bindings");
        Check(ShortcutService.Assign(assignment, "Freeze", "S", true, out _) && assignment["Spotlight"] == "" && ShortcutService.Validate(assignment) == null, "Confirmed reassignment removes old binding");
        SettingsService.Current.Shortcuts = new() { ["Freeze"] = "A", ["Scene1"] = "1" };
        Check(ShortcutService.FindAction(System.Windows.Input.Key.A, System.Windows.Input.ModifierKeys.None) == "Freeze", "Route bare letter");
        Check(ShortcutService.FindAction(System.Windows.Input.Key.D1, System.Windows.Input.ModifierKeys.None) == "Scene1", "Route bare digit");
        Check(ShortcutService.FindAction(System.Windows.Input.Key.A, System.Windows.Input.ModifierKeys.Control) == null, "Modifiers remain exact");
        SettingsService.Current.Shortcuts = new();
        var draft = new Dictionary<string, string>(defaults);
        draft["Freeze"] = draft["Spotlight"];
        Check(ShortcutService.Validate(draft) != null, "Reject duplicate shortcuts");
        foreach (var reserved in new[] { "Escape", "Alt+F4", "Win+A", "Ctrl+Tab", "Ctrl+Enter" })
        {
            draft["Freeze"] = reserved;
            Check(ShortcutService.Validate(draft) != null, "Reject reserved shortcut " + reserved);
        }
        draft["Freeze"] = "";
        Check(ShortcutService.Validate(draft) == null, "Allow explicitly disabled shortcut");
        SettingsService.Current.Shortcuts = new() { ["Freeze"] = "Ctrl+F8", ["Cursor"] = "" };
        Check(ShortcutService.FindAction(System.Windows.Input.Key.F, System.Windows.Input.ModifierKeys.None) == null, "Old shortcut no longer active");
        Check(ShortcutService.FindAction(System.Windows.Input.Key.F8, System.Windows.Input.ModifierKeys.Control) == "Freeze", "New shortcut active");
        Check(ShortcutService.FindAction(System.Windows.Input.Key.C, System.Windows.Input.ModifierKeys.None) == null, "Disabled action remains disabled");
        var json = System.Text.Json.JsonSerializer.Serialize(SettingsService.Current);
        var reloaded = System.Text.Json.JsonSerializer.Deserialize<PresentationApp.Settings.AppSettings>(json)!;
        Check(reloaded.Shortcuts["Freeze"] == "Ctrl+F8" && reloaded.Shortcuts["Cursor"] == "", "Shortcut preferences survive serialization");
        var settings = new SettingsWindow();
        settings.Rows.First(r => r.Id == "Freeze").Gesture = "F2";
        Check(SettingsService.Current.Shortcuts["Freeze"] == "Ctrl+F8", "Editing settings draft leaves live shortcuts unchanged");
        settings.Rows.First(r => r.Id == "Freeze").Gesture = "Ctrl+F8";
        var root = (Grid)settings.Content;
        foreach (var size in new[] { new Size(700, 620), new Size(560, 410) })
        {
            root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
            Save(root, size, Path.Combine(output, $"settings-{size.Width}.png"));
            Check(Descendants<Button>(root).Any(b => Equals(b.Content, "Salvar") && b.IsVisible == root.IsVisible), "Settings has save action at compact size");
        }
        var tabs = Descendants<TabControl>(root).Single();
        tabs.SelectedIndex = 1;
        foreach (var size in new[] { new Size(900, 700), new Size(700, 520) })
        {
            root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
            Save(root, size, Path.Combine(output, $"settings-appearance-{size.Width}.png"));
        }
        SettingsService.Current.General.Theme = "Light";
        AppearanceService.Apply();
        root.Measure(new Size(900, 700)); root.Arrange(new Rect(0, 0, 900, 700)); root.UpdateLayout();
        Save(root, new Size(900, 700), Path.Combine(output, "settings-appearance-light.png"));
        SettingsService.Current.General.Theme = "Dark";
        AppearanceService.Apply();
        tabs.SelectedItem = tabs.Items.Cast<TabItem>().First(t => Equals(t.Header, "Versão e atualizações"));
        root.Measure(new Size(700, 620)); root.Arrange(new Rect(0, 0, 700, 620)); root.UpdateLayout();
        Save(root, new Size(700, 620), Path.Combine(output, "settings-version.png"));
        settings.Close();
        SettingsService.Current.Shortcuts = new();
    }
    private static void CheckUpdateFlow(string output)
    {
        var prompt = new UpdateWindow("0.1.15-rc.10", "https://github.com/estudiopequenocavaleiro/contracena/releases", false);
        var promptContent = (Border)prompt.Content;
        promptContent.Measure(new Size(460, 270)); promptContent.Arrange(new Rect(0, 0, 460, 270)); promptContent.UpdateLayout();
        Save(promptContent, new Size(460, 270), Path.Combine(output, "update-prompt.png"));
        Check(Descendants<Button>(promptContent).Any(b => Equals(b.Content, "Atualizar"))
            && Descendants<Button>(promptContent).Any(b => Equals(b.Content, "Depois")), "Update asks for consent");
        prompt.Close();

        var progress = new UpdateWindow("0.1.15-rc.10", null, true);
        progress.SetProgress(40);
        var progressContent = (Border)progress.Content;
        progressContent.Measure(new Size(460, 270)); progressContent.Arrange(new Rect(0, 0, 460, 270)); progressContent.UpdateLayout();
        Save(progressContent, new Size(460, 270), Path.Combine(output, "update-progress.png"));
        Check(Descendants<ProgressBar>(progressContent).Single().Value == 40, "Download progress is visible");
        progress.Close();

        var localFeed = Path.GetFullPath(Path.Combine("Releases", "0.1.15-rc.9"));
        if (File.Exists(Path.Combine(localFeed, "releases.win.json")))
        {
            var packages = Path.Combine(output, "update-packages");
            Directory.CreateDirectory(packages);
            var locator = new Velopack.Locators.TestVelopackLocator("Contracena", "0.1.14-beta", packages);
            var manager = new Velopack.UpdateManager(new Velopack.Sources.SimpleFileSource(new DirectoryInfo(localFeed)), null, locator);
            var update = manager.CheckForUpdatesAsync().GetAwaiter().GetResult();
            Check(update?.TargetFullRelease.Version.ToString() == "0.1.15-rc.9", "Installed beta detects newer local feed");
        }
        var nextFeed = Path.GetFullPath(Path.Combine("Releases", "0.1.15-rc.10"));
        if (File.Exists(Path.Combine(nextFeed, "releases.win.json")))
        {
            var packages = Path.Combine(output, "update-packages");
            Directory.CreateDirectory(packages);
            var locator = new Velopack.Locators.TestVelopackLocator("Contracena", "0.1.15-rc.9", packages);
            var manager = new Velopack.UpdateManager(new Velopack.Sources.SimpleFileSource(new DirectoryInfo(nextFeed)), null, locator);
            var update = manager.CheckForUpdatesAsync().GetAwaiter().GetResult();
            Check(update?.TargetFullRelease.Version.ToString() == "0.1.15-rc.10", "Installed rc.9 detects rc.10 local feed");
        }
        var staticFeed = Path.GetFullPath(Path.Combine("docs", "updates"));
        var staticLocator = new Velopack.Locators.TestVelopackLocator("Contracena", "0.1.15-rc.10", Path.Combine(output, "update-packages"));
        var staticManager = new Velopack.UpdateManager(new Velopack.Sources.SimpleFileSource(new DirectoryInfo(staticFeed)), null, staticLocator);
        var staticUpdate = staticManager.CheckForUpdatesAsync().GetAwaiter().GetResult();
        Check(staticUpdate?.TargetFullRelease.Version.ToString() == PublishedFeedVersion(), "Static feed exposes the published version without GitHub API");
    }
    private static void CheckRemoteUpdateFeed(string output, bool download)
    {
        var packages = Path.Combine(output, "remote-update-packages");
        Directory.CreateDirectory(packages);
        var betaLocator = new Velopack.Locators.TestVelopackLocator("Contracena", "0.1.15-rc.10", packages);
        var betaSource = new Velopack.Sources.SimpleWebSource("https://raw.githubusercontent.com/estudiopequenocavaleiro/contracena/main/docs/updates");
        var manager = new Velopack.UpdateManager(betaSource, null, betaLocator);
        var beta = manager.CheckForUpdatesAsync().GetAwaiter().GetResult();
        var publishedVersion = PublishedFeedVersion();
        Check(beta?.TargetFullRelease.Version.ToString() == publishedVersion, "Public static feed offers the published version");
        if (download && beta != null)
        {
            manager.DownloadUpdatesAsync(beta).GetAwaiter().GetResult();
            Check(Directory.GetFiles(packages, $"Contracena-{publishedVersion}-full.nupkg", SearchOption.AllDirectories).Length > 0,
                "Public package downloads through absolute URL in static feed");
        }
    }
    private static string PublishedFeedVersion()
    {
        using var feed = JsonDocument.Parse(File.ReadAllText(Path.Combine("docs", "updates", "releases.win.json")));
        return feed.RootElement.GetProperty("Assets")[0].GetProperty("Version").GetString()!;
    }
    private static void CheckSpotlight(string output)
    {
        foreach (var anchor in new[] { new Point(0, 0), new Point(1920, 0), new Point(0, 1080), new Point(1920, 1080), new Point(960, 540) })
        {
            var pan = PresentationApp.Helpers.SpotlightViewport.ZoomAt(anchor, 1, 2, 0, 0);
            var crop = PresentationApp.Helpers.SpotlightViewport.Crop(1920, 1080, 2, pan.X, pan.Y);
            Check(Math.Sign(crop.X + crop.Width / 2 - 960) == Math.Sign(anchor.X - 960)
                && Math.Sign(crop.Y + crop.Height / 2 - 540) == Math.Sign(anchor.Y - 540), "Zoom follows correct corner from first step");
            foreach (var size in new[] { new Size(960, 540), new Size(800, 500), new Size(1500, 600) })
            {
                double scale = Math.Min(size.Width / 1920, size.Height / 1080);
                var offset = new Point((size.Width - 1920 * scale) / 2, (size.Height - 1080 * scale) / 2);
                var matrix = PresentationApp.Helpers.SpotlightViewport.PreviewTransform(size, crop, true);
                var center = new Point(offset.X + (crop.X + crop.Width / 2) * scale, offset.Y + (crop.Y + crop.Height / 2) * scale);
                Check((matrix.Transform(center) - new Point(size.Width / 2, size.Height / 2)).Length < .001, "Expanded crop centered without distortion");
                var inverse = matrix; inverse.Invert();
                Check((inverse.Transform(matrix.Transform(center)) - center).Length < .001, "Preview coordinate round trip");
            }
        }
        AnnotationState.IsEnabled = true;
        SpotlightState.IsEnabled = true;
        SpotlightState.ZoomLevel = 2;
        SpotlightState.PanX = -300; SpotlightState.PanY = 120;
        var scene = new Scene(); scene.Sources.Add(new TestSource(SolidFrame(1920, 1080, Colors.White)));
        var preview = new PreviewCanvas { DataContext = scene };
        preview.Measure(new Size(800, 500)); preview.Arrange(new Rect(0, 0, 800, 500)); preview.UpdateLayout();
        var sources = (ItemsControl)preview.FindName("SourcesItemsControl");
        var overlay = (AnnotationCanvas)preview.FindName("AnnotationOverlay");
        overlay.IsAnnotationEnabled = true;
        preview.ToggleSpotlightPreview(); preview.UpdateLayout();
        var ink = (Canvas)overlay.FindName("InkCanvas");
        var point = new Point(1260, 420);
        var mappedInk = ink.TranslatePoint(point, preview);
        var mappedSource = sources.TranslatePoint(new Point(point.X * 800 / 1920, 25 + point.Y * 800 / 1920), preview);
        Check((mappedInk - mappedSource).Length < .01, "Expanded annotation and source WPF coordinates coincide");
        Check((preview.TranslatePoint(mappedInk, ink) - point).Length < .01, "Expanded pointer inverse reaches original ink coordinates");
        Check(Math.Abs(mappedInk.X - 400) < .01 && Math.Abs(mappedInk.Y - 250) < .01, "Focused canvas point fills preview center");
        Save(preview, new Size(800, 500), Path.Combine(output, "spotlight-expanded.png"));
        preview.ToggleSpotlightPreview(); preview.UpdateLayout();
        Check((ink.TranslatePoint(point, preview) - sources.TranslatePoint(new Point(point.X * 800 / 1920, 25 + point.Y * 800 / 1920), preview)).Length < .01, "Context preview keeps annotations aligned");
        Check(SpotlightState.ZoomLevel == 2 && SpotlightState.PanX == -300, "Preview mode does not alter transmission viewport");
        preview.ResetZoom(); SpotlightState.IsEnabled = false; AnnotationState.IsEnabled = false;
    }

    private static void CheckShutdown()
    {
        var control = new MainWindow { ShowActivated = false };
        control.Show();
        var vm = (MainViewModel)control.DataContext;
        Check(vm.PresentationButtonText == "Iniciar transmissão", "Button starts in idle state");
        vm.TogglePresentationCommand.Execute(null);
        Check(vm.PresentationButtonText == "Encerrar transmissão" && OutputManager.Instance.PresentationWindow != null,
            "Same button opens output and changes label");
        vm.TogglePresentationCommand.Execute(null);
        Check(vm.PresentationButtonText == "Iniciar transmissão" && OutputManager.Instance.PresentationWindow == null,
            "Same button closes output and restores label");
        OutputManager.Instance.OpenPresentationWindow(false);
        OutputManager.Instance.ClosePresentationWindow();
        Check(control.IsVisible, "Closing only output leaves control open");
        OutputManager.Instance.OpenPresentationWindow(false);
        CaptureLoop.Instance.Start();
        CursorHighlightState.IsEnabled = true;
        control.Close();
        Check(OutputManager.Instance.PresentationWindow == null, "Closing control closes output");
        Check(!CaptureLoop.Instance.IsRunning && CaptureLoop.Instance.Scene == null, "Closing control stops capture and invalidates pending scene");
        Check(!CursorHighlightState.IsEnabled, "Closing control stops cursor sampling");
    }
    private static void CheckCursorMapping()
    {
        var capture = new Rect(-1920, 100, 1920, 1080);
        foreach (var scale in new[] { 1.0, .75, .5, .25 })
        {
            int width = (int)(1920 * scale), height = (int)(1080 * scale);
            Check(CursorHighlightState.TryMap(new Point(-960, 640), capture, width, height, out var p)
                && p == new Point(width / 2.0, height / 2.0), "Cursor center independent of capture quality");
        }
        Check(!CursorHighlightState.TryMap(new Point(0, 640), capture, 1920, 1080, out _), "Cursor right edge excluded");
        Check(!CursorHighlightState.TryMap(new Point(-1921, 640), capture, 1920, 1080, out _), "Cursor outside source excluded");
        Check(!CursorHighlightState.TryMap(new Point(0, 0), Rect.Empty, 1920, 1080, out _), "Empty source excluded");
        var frame = SolidFrame(320, 180, Colors.White);
        Check(ReferenceEquals(frame, CursorHighlightState.Apply(new TestSource(frame), frame)), "Disabled cursor preserves original frame");
        double originalRadius = SettingsService.Current.General.CursorRadius;
        CursorHighlightState.IsEnabled = true;
        try
        {
            Check(!CursorHighlightState.ResizeWithWheel(120, System.Windows.Input.ModifierKeys.Alt), "Alt + wheel does not resize cursor");
            Check(CursorHighlightState.ResizeWithWheel(120, System.Windows.Input.ModifierKeys.Shift)
                && SettingsService.Current.General.CursorRadius == originalRadius + 2, "Shift + wheel increases cursor size");
            SettingsService.Current.General.CursorRadius = 64;
            Check(CursorHighlightState.ResizeWithWheel(120, System.Windows.Input.ModifierKeys.Shift)
                && SettingsService.Current.General.CursorRadius == 64, "Cursor size respects upper bound");
        }
        finally
        {
            CursorHighlightState.IsEnabled = false;
            SettingsService.Current.General.CursorRadius = originalRadius;
        }
    }
    private static void CheckAspectRatios()
    {
        foreach (var size in new[] { new Size(1920, 1080), new Size(1024, 768), new Size(1280, 720), new Size(800, 1200) })
        {
            var source = SolidFrame((int)size.Width, (int)size.Height, Colors.White);
            var scene = new Scene();
            scene.Sources.Add(new TestSource(source));
            var frame = SceneCompositor.Instance.RenderSceneFromCurrentFrames(scene, 1920, 1080, false)!;
            var ratio = Math.Min(1920 / size.Width, 1080 / size.Height);
            var expected = new Rect((1920 - size.Width * ratio) / 2, (1080 - size.Height * ratio) / 2,
                size.Width * ratio, size.Height * ratio);
            var pixels = Pixels(frame);
            var left = 1920;
            var top = 1080;
            var right = -1;
            var bottom = -1;
            for (int y = 0; y < 1080; y++)
            for (int x = 0; x < 1920; x++)
            {
                if (pixels[(y * 1920 + x) * 4] < 128) continue;
                left = Math.Min(left, x); top = Math.Min(top, y);
                right = Math.Max(right, x); bottom = Math.Max(bottom, y);
            }
            Check(Math.Abs(left - expected.Left) <= 1 && Math.Abs(top - expected.Top) <= 1
                && Math.Abs(right + 1 - expected.Right) <= 1 && Math.Abs(bottom + 1 - expected.Bottom) <= 1,
                $"Preserve aspect ratio for {size}");
        }

        var window = new DwmPresentationWindow();
        var image = (Image)window.FindName("FrameLayer");
        var grid = (Grid)window.Content;
        window.SetFrame(SolidFrame(1920, 1080, Colors.White));
        foreach (var size in new[] { new Size(960, 540), new Size(1024, 768), new Size(2560, 1080) })
        {
            grid.Measure(size);
            grid.Arrange(new Rect(size));
            grid.UpdateLayout();
            Check(image.Stretch == Stretch.Uniform, "Output uses published aspect-fit behavior");
            var expectedRatio = Math.Min(size.Width / 1920, size.Height / 1080);
            Check(Math.Abs(image.ActualWidth - 1920 * expectedRatio) < 1
                && Math.Abs(image.ActualHeight - 1080 * expectedRatio) < 1, $"Output fit at {size}");
        }
    }

    private static void CheckTransitions()
    {
        var compositor = SceneCompositor.Instance;
        var white = SolidFrame(320, 180, Colors.White);
        var red = SolidFrame(320, 180, Colors.Red);
        foreach (var effect in new[] { "Fade", "Corte", "Zoom", "Slide" })
        {
            Check(ReferenceEquals(white, compositor.RenderTransitionFrame(white, red, 0, effect)), $"{effect} starts on old frame");
            Check(ReferenceEquals(red, compositor.RenderTransitionFrame(white, red, 1, effect)), $"{effect} ends on new frame");
            foreach (var progress in new[] { 0.01, 0.25, 0.5, 0.75, 0.99 })
            {
                var result = compositor.RenderTransitionFrame(white, white, progress, effect);
                var pixels = Pixels(result);
                // Interior corners catch margins; the center catches darkening during cross-fades.
                foreach (var (x, y) in new[] { (2, 2), (317, 2), (2, 177), (317, 177), (160, 90) })
                {
                    var offset = (y * result.PixelWidth + x) * 4;
                    Check(pixels[offset] >= 253 && pixels[offset + 1] >= 253 && pixels[offset + 2] >= 253,
                        $"{effect} at {progress}: no black exposure at ({x}, {y})");
                }
            }
        }
    }

    private static void CheckDelayedCapture()
    {
        var loop = CaptureLoop.Instance;
        var renderer = PresentationRenderer.Instance;
        renderer.SetIdle();
        var old = new DelayedSource();
        var oldScene = new Scene();
        oldScene.Sources.Add(old);
        loop.Scene = oldScene;
        int delivered = 0;
        EventHandler<BitmapSource?> handler = (_, _) => delivered++;
        loop.FrameReady += handler;

        Tick(loop);
        PumpUntil(() => old.Started, "Delayed capture starts");
        var next = new Scene();
        next.Sources.Add(new TestSource(SolidFrame(32, 18, Colors.White)));
        loop.Scene = next;
        old.Complete(SolidFrame(32, 18, Colors.Red));
        PumpUntil(() => !CaptureBusy(loop), "Old capture finishes");
        Pump();
        Check(delivered == 0, "Reject old scene frame after scene switch");

        Tick(loop);
        PumpUntil(() => delivered > 0, "Idle preview still receives new scene frames");
        Check(delivered == 1, "Deliver the new scene exactly once");
        loop.FrameReady -= handler;
        loop.Scene = null;
    }

    private static void CheckControls(string output)
    {
        var window = new MainWindow();
        var vm = (MainViewModel)window.DataContext;
        var root = (Grid)window.Content;
        foreach (var size in new[] { new Size(1100, 660), new Size(800, 460) })
        {
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            window.ApplyLayoutPreset();
            root.InvalidateMeasure();
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var workspace = (Grid)window.FindName("WorkspaceGrid");
            Check(workspace.ColumnDefinitions.Sum(c => c.ActualWidth) <= size.Width - 40 + 1, "Panels fit the available window width at " + size.Width);
            Save(root, size, Path.Combine(output, $"controls-{size.Width}.png"));
        }

        var panelSettings = SettingsService.Current.General;
        var previousSceneWidth = panelSettings.ScenePanelWidth;
        var previousToolsWidth = panelSettings.ToolsPanelWidth;
        panelSettings.ScenePanelWidth = panelSettings.ToolsPanelWidth = 160;
        root.Measure(new Size(1100, 700)); root.Arrange(new Rect(0, 0, 1100, 700));
        window.ApplyLayoutPreset(); root.UpdateLayout();
        var narrowWorkspace = (Grid)window.FindName("WorkspaceGrid");
        var transitionControls = Descendants<SceneTransitionControls>(root).Single();
        var sceneActions = (Grid)window.FindName("SceneActionsGrid");
        var transitionGrid = (Grid)transitionControls.FindName("TransitionGrid");
        var speeds = (Grid)transitionControls.FindName("TransitionSpeedGrid");
        Check(sceneActions.ColumnDefinitions.Count == 2 && Grid.GetColumnSpan(sceneActions.Children[2]) == 2
            && transitionGrid.ColumnDefinitions.Count == 6 && Grid.GetColumnSpan(transitionGrid.Children[3]) == 3
            && speeds.ColumnDefinitions.Count == 2 && Grid.GetColumnSpan(speeds.Children[2]) == 2,
            "Narrow scenes panel stacks actions and transitions");
        Check(((UniformGrid)window.FindName("AnnotationToolsGrid")).Columns == 2
            && ((UniformGrid)window.FindName("InkLifetimeGrid")).Columns == 2,
            "Narrow tools panel stacks drawing tools and ink duration");
        Check(((TextBlock)window.FindName("ClearAnnotationsLabel")).Visibility == Visibility.Collapsed,
            "Narrow tools panel shows only the clear icon");
        Check(((Grid)window.FindName("RootGrid")).RowDefinitions[2].Height.Value == 34,
            "Footer reserves a fixed height so scene controls do not move on hover");
        Check(narrowWorkspace.ColumnDefinitions[1].ActualWidth > 400,
            "Compact side panels return space to preview");
        Save(root, new Size(1100, 700), Path.Combine(output, "controls-narrow-panels.png"));
        var sceneSplitter = (GridSplitter)window.FindName("ScenesSplitter");
        void DoubleClickSceneSplitter() => sceneSplitter.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        { RoutedEvent = Control.MouseDoubleClickEvent });
        DoubleClickSceneSplitter();
        root.Measure(new Size(1100, 700)); root.Arrange(new Rect(0, 0, 1100, 700)); root.UpdateLayout();
        Check(panelSettings.ScenePanelWidth >= 280 && transitionGrid.ColumnDefinitions.Count == 5,
            "Scene divider double click restores a width with five transition icons in one row");
        DoubleClickSceneSplitter();
        Check(panelSettings.ScenePanelWidth == 160, "Scene divider double click returns to minimum width");
        panelSettings.ScenePanelWidth = previousSceneWidth;
        panelSettings.ToolsPanelWidth = previousToolsWidth;
        window.ApplyLayoutPreset(); root.UpdateLayout();

        // Expanded footer overlaps the workspace instead of changing its height.
        var footer = (Border)window.FindName("NormalFooter");
        var actionsBefore = sceneActions.TransformToAncestor(root).Transform(new Point(0, 0)).Y;
        footer.Height = 68;
        footer.Padding = new Thickness(20, 10, 20, 10);
        root.Measure(new Size(1100, 700)); root.Arrange(new Rect(0, 0, 1100, 700)); root.UpdateLayout();
        Check(footer.ActualHeight == 68 && Math.Abs(sceneActions.TransformToAncestor(root).Transform(new Point(0, 0)).Y - actionsBefore) < 1,
            "Expanded footer has its own background without shifting scene controls");
        Save(root, new Size(1100, 700), Path.Combine(output, "controls-footer-expanded.png"));
        footer.Height = 34;
        footer.Padding = new Thickness(12, 3, 12, 3);
        root.UpdateLayout();

        foreach (var area in new[] { "Ferramentas", "Cenas", "Preview" })
        {
            var help = new HelpWindow(area, window);
            var content = (Grid)help.Content;
            var size = new Size(540, 600);
            content.Measure(size); content.Arrange(new Rect(size)); content.UpdateLayout();
            Check(Descendants<Border>(content).Count(b => b.CornerRadius.TopLeft == 12) >= 5, "Help cards for " + area);
            Save(content, size, Path.Combine(output, $"help-{area}.png"));
            help.Close();
        }

        Check(vm.AnnotationThickness == 8 && AnnotationState.CurrentThickness == 8, "Default stroke thickness is 8 px");
        Check(vm.SelectedScene?.Name == "Cena 1", "First scene defaults to Cena 1");
        var originalScene = vm.SelectedScene;
        var originalPreview = window.FindName("PreviewCanvas");
        var originalState = PresentationRenderer.Instance.State;
        var originalTool = AnnotationState.CurrentTool;
        foreach (var size in new[] { new Size(1280, 720), new Size(800, 500) })
        {
            window.SetPresentationMode(true);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            Check(window.IsPresentationMode && window.WindowStyle == WindowStyle.None, "Presentation mode removes window chrome");
            Check(((FrameworkElement)window.FindName("NormalHeader")).Visibility == Visibility.Collapsed, "Presentation hides configuration header");
            Check(((FrameworkElement)window.FindName("CompactPanel")).Visibility == Visibility.Visible, "Compact controls visible");
            Check(((FrameworkElement)window.FindName("PreviewPanel")).ActualWidth > size.Width * .70, "Preview has priority in presentation mode");
            var halfButton = (Button)window.FindName("CompactHalfScreenButton");
            halfButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(((UniformGrid)window.FindName("CompactToolsGrid")).Columns == 2
                && ((Grid)window.FindName("WorkspaceGrid")).ColumnDefinitions[2].Width.Value == 150,
                "Half-screen mode stacks compact tools and narrows its sidebar");
            var exitButton = (Button)window.FindName("CompactExitButton");
            Check(VisualTreeHelper.GetParent(exitButton) is UniformGrid topControls && topControls.Children.Count == 3
                && exitButton.Width == 36, "Presentation actions form one compact icon row");
            Check(((UniformGrid)window.FindName("CompactToolsGrid")).Children.OfType<Button>().All(b => b.Width == 52 && b.Height == 50)
                && ((UniformGrid)window.FindName("CompactDrawingGrid")).Children.OfType<Button>().All(b => b.Width == 52 && b.Height == 50),
                "Half-screen tools and drawing controls use larger touch targets");
            var sideButton = (Button)window.FindName("CompactSideButton");
            var sideIcon = (MahApps.Metro.IconPacks.PackIconLucide)window.FindName("CompactSideIcon");
            Check(sideButton.IsEnabled && sideIcon.Kind == MahApps.Metro.IconPacks.PackIconLucideKind.ArrowLeft
                && Equals(sideButton.ToolTip, "Mover painel para esquerda"),
                "Half-screen mode starts on the right and offers to move left");
            sideButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(sideIcon.Kind == MahApps.Metro.IconPacks.PackIconLucideKind.ArrowRight, "Half-screen side control switches direction");
            if (size.Width == 1280)
            {
                var halfSize = new Size(640, 720);
                root.Measure(halfSize); root.Arrange(new Rect(halfSize)); root.UpdateLayout();
                Check(((FrameworkElement)window.FindName("PreviewPanel")).ActualWidth > halfSize.Width * .55,
                    "Half-screen mode preserves most space for preview");
                Save(root, halfSize, Path.Combine(output, "presentation-half-640.png"));
                root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
            }
            halfButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(((UniformGrid)window.FindName("CompactToolsGrid")).Columns == 3,
                "Full-screen compact layout returns on toggle");
            Check(ReferenceEquals(originalPreview, window.FindName("PreviewCanvas")) && ReferenceEquals(originalScene, vm.SelectedScene), "Mode keeps existing preview and selected scene");
            Check(PresentationRenderer.Instance.State == originalState && AnnotationState.CurrentTool == originalTool, "Mode does not modify output or active tool");
            var options = (Expander)window.FindName("CompactAnnotationOptions");
            double expandedHeight = options.ActualHeight;
            var previousColor = AnnotationState.CurrentColor;
            double previousThickness = AnnotationState.CurrentThickness;
            options.IsExpanded = false;
            root.UpdateLayout();
            Check(options.ActualHeight < expandedHeight, "Collapsing annotation settings frees vertical space");
            Check(AnnotationState.CurrentColor == previousColor && AnnotationState.CurrentThickness == previousThickness
                && AnnotationState.CurrentTool == originalTool, "Collapsing preserves drawing settings");
            Save(root, size, Path.Combine(output, $"presentation-collapsed-{size.Width}.png"));
            options.IsExpanded = true;
            root.UpdateLayout();
            Save(root, size, Path.Combine(output, $"presentation-{size.Width}.png"));
            window.SetPresentationMode(false);
            Check(!window.IsPresentationMode && window.WindowStyle == WindowStyle.SingleBorderWindow, "Normal chrome restored");
            Check(((FrameworkElement)window.FindName("CompactPanel")).Visibility == Visibility.Collapsed, "Compact panel hidden on exit");
        }
        window.SetPresentationMode(true, startHalfScreen: true);
        Check(((UniformGrid)window.FindName("CompactToolsGrid")).Columns == 2
            && ((MahApps.Metro.IconPacks.PackIconLucide)window.FindName("CompactSideIcon")).Kind == MahApps.Metro.IconPacks.PackIconLucideKind.ArrowLeft,
            "Half-screen shortcut can enter presentation directly on the right");
        window.SetPresentationMode(false);
        var palette = Descendants<AnnotationStyleControls>(root).First();
        var buttons = Descendants<Button>(palette).Where(b => b.CommandParameter is string s && s.StartsWith("#")).ToList();
        Check(buttons.Count == 9, "Nine circular color swatches");
        foreach (var button in buttons)
        {
            button.Command.Execute(button.CommandParameter);
            palette.UpdateLayout();
            Check(buttons.Count(b => Equals(b.Tag, true)) == 1 && Equals(button.Tag, true), "Exactly one selected color");
            Check(button.BorderBrush is SolidColorBrush ring && button.Background is SolidColorBrush swatch
                && ring.Color == swatch.Color, "Selected color has a visible matching ring");
        }
        var slider = (Slider)palette.FindName("ThicknessSlider");
        slider.Value = 9;
        Check(vm.AnnotationThickness == 9 && AnnotationState.CurrentThickness == 9, "Thickness binding reaches drawing state");
        vm.SelectAnnotationColorCommand.Execute("#8B5CF6");
        vm.AnnotationThickness = 3;
        var transitions = Descendants<SceneTransitionControls>(root).Single();
        foreach (var button in Descendants<Button>(transitions))
        {
            button.Command.Execute(button.CommandParameter);
            transitions.UpdateLayout();
            Check(Equals(button.Tag, true), $"Transition option selectable: {button.CommandParameter}");
            Check(button.BorderBrush is SolidColorBrush border && border.Color == (Color)ColorConverter.ConvertFromString("#A78BFA"),
                "Selected transition option has a visible border");
        }
        var compactPalette = (AnnotationStyleControls)window.FindName("CompactAnnotationStyle");
        var compactSlider = (Slider)compactPalette.FindName("ThicknessSlider");
        compactSlider.Value = 8;
        Check(vm.AnnotationThickness == 8 && slider.Value == 8 && AnnotationState.CurrentThickness == 8,
            "Compact thickness synchronizes with normal controls and ink");
        var compactColors = Descendants<Button>(compactPalette).Where(b => b.CommandParameter is string c && c.StartsWith("#")).ToList();
        Check(compactColors.Count == 9, "Compact palette contains all nine colors");
        compactColors[0].Command.Execute(compactColors[0].CommandParameter);
        Check(AnnotationState.CurrentColor == (Color)ColorConverter.ConvertFromString("#8B5CF6"), "Compact palette updates ink color");

        var selectionScene = vm.SelectedScene!;
        var selected = new TestSource(SolidFrame(320, 180, Colors.White));
        selectionScene.Sources.Add(selected);
        selectionScene.SelectedSource = selected;
        root.Measure(new Size(1100, 700)); root.Arrange(new Rect(0, 0, 1100, 700)); root.UpdateLayout();
        Check(selected.IsSelected, "Model selection activates source border");
        var properties = (Border)window.FindName("SourcePropertiesPanel");
        properties.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent });
        Check(ReferenceEquals(selectionScene.SelectedSource, selected), "Source property clicks preserve selection");
        var sourceBorder = Descendants<Border>(root).First(b => b.Name == "SourceBorder");
        sourceBorder.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent });
        Check(selected.IsSelected, "Clicking source preserves selection");
        root.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent });
        Check(selectionScene.SelectedSource == null && !selected.IsSelected, "Outside click clears model and visible border");
        selectionScene.SelectedSource = selected;
        selectionScene.SelectedSource = null;
        Check(!selected.IsSelected, "Programmatic deselection also removes handles");
        selectionScene.Sources.Remove(selected);
        vm.SelectSceneTransitionCommand.Execute("Nenhuma");
        vm.SelectSceneTransitionDurationCommand.Execute("Rapida");
        var lightSettings = SettingsService.Current.General;
        lightSettings.Theme = "Light";
        AppearanceService.Apply();
        root.Measure(new Size(1100, 700)); root.Arrange(new Rect(0, 0, 1100, 700)); root.UpdateLayout();
        Save(root, new Size(1100, 700), Path.Combine(output, "controls-light.png"));
        var scenePanel = (Border)window.FindName("NormalScenesPanel");
        Check(scenePanel.Background is SolidColorBrush surface && surface.Color == Colors.White, "Light theme updates existing panel");
        var previewSurface = (Grid)((PreviewCanvas)window.FindName("PreviewCanvas")).Content;
        Check(previewSurface.Background is SolidColorBrush previewBrush && previewBrush.Color == (Color)ColorConverter.ConvertFromString("#D7DCE6"),
            "Light theme gives preview a light gray background");
        Check(((Grid)window.FindName("WorkspaceGrid")).ColumnDefinitions[1].ActualWidth >= 240, "Resizable panels preserve preview minimum");
        lightSettings.Theme = "Dark";
        AppearanceService.Apply();
        Check(scenePanel.Background is SolidColorBrush darkSurface && darkSurface.Color != Colors.White, "Theme switch restores dark panel");
        var effects = Descendants<Button>(transitions).Where(b => b.CommandParameter is string p && new[] { "Nenhuma", "Corte", "Fade", "Zoom", "Slide" }.Contains(p)).ToList();
        Check(effects.Count == 5 && effects.All(b => b.ToolTip != null), "All five compact transitions have tooltips");
        Check(effects.Select(b => b.TranslatePoint(new Point(), transitions).Y).Distinct().Count() == 1, "Transitions occupy one row");
        SavePanel(transitions, 232, 192, Path.Combine(output, "transitions.png"));
        SavePanel(palette, 224, 120, Path.Combine(output, "annotation.png"));
    }

    private static void SavePanel(FrameworkElement panel, int width, int height, string path)
    {
        panel.Measure(new Size(width, height));
        panel.Arrange(new Rect(0, 0, width, height));
        panel.UpdateLayout();
        Save(panel, new Size(width, height), path);
    }

    private static void Save(Visual visual, Size size, string path)
    {
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T item) yield return item;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static BitmapSource SolidFrame(int width, int height, Color color)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B; pixels[i + 1] = color.G; pixels[i + 2] = color.R; pixels[i + 3] = 255;
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] Pixels(BitmapSource bitmap)
    {
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        return pixels;
    }

    private static void Tick(CaptureLoop loop) =>
        typeof(CaptureLoop).GetMethod("OnTick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(loop, new object?[] { null, EventArgs.Empty });

    private static bool CaptureBusy(CaptureLoop loop) =>
        (bool)typeof(CaptureLoop).GetField("_captureInProgress", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(loop)!;

    private static void Pump() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void PumpUntil(Func<bool> condition, string message)
    {
        var watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < 5000)
        {
            Pump();
            Thread.Sleep(5);
        }
        Check(condition(), message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }

    private sealed class TestSource : SourceBase
    {
        public TestSource(BitmapSource frame) => CurrentFrame = frame;
        public override Task<BitmapSource?> CaptureAsync() => Task.FromResult(CurrentFrame);
    }

    private sealed class DelayedSource : SourceBase
    {
        private readonly TaskCompletionSource<BitmapSource?> _frame = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Started;
        public override Task<BitmapSource?> CaptureAsync()
        {
            Started = true;
            return _frame.Task;
        }
        public void Complete(BitmapSource frame) => _frame.SetResult(frame);
    }
}
