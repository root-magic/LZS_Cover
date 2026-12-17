namespace LzsCover.App;

using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LzsCover.App.ViewModels;
using LzsCover.Core.SelfTest;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            string? selfTestPath = ReadOption(e.Args, "--selftest");
            if (selfTestPath is not null)
            {
#if HARDWARE_APP
                await RunSmokeAsync(selfTestPath);
#else
                WriteSelfTest(selfTestPath);
#endif
                Shutdown();
                return;
            }

            string? smokePath = ReadOption(e.Args, "--smoke");
            if (smokePath is not null)
            {
                await RunSmokeAsync(smokePath);
                Shutdown();
                return;
            }

            string? renderPath = ReadOption(e.Args, "--render");
            var viewModel = new MainViewModel();

            if (renderPath is not null)
            {
                TextWriterTraceListener? bindingLog = StartBindingTrace(renderPath);
                viewModel.AutoPlay = false;
                if (e.Args.Contains("--dark", StringComparer.OrdinalIgnoreCase))
                {
                    viewModel.ApplyTheme(true);
                }

                bool hardwarePreview = e.Args.Contains("--hardware");
#if HARDWARE_APP
                hardwarePreview = true;
#endif
                if (!hardwarePreview)
                    await viewModel.RunAsync();
                if (ReadOption(e.Args, "--exact") is string exactEvent && int.TryParse(exactEvent, out int eventIndex))
                {
                    viewModel.ShowExactEventAt(eventIndex);
                }

                if (e.Args.Contains("--guide"))
                {
                    RenderPreview(new Views.UserGuideWindow(), renderPath);
                    Shutdown();
                    return;
                }
                if (e.Args.Contains("--functions", StringComparer.OrdinalIgnoreCase))
                {
                    var functions = new Views.FunctionsWindow();
                    RenderPreview(functions, renderPath);
                    bindingLog?.Flush();
                    Shutdown();
                    return;
                }

                if (hardwarePreview)
                {
                    var hardware = new Views.HardwareWindow(Views.SignalModel.Example);
                    if (e.Args.Contains("--first-pulse")) hardware.ShowFirstPulse(!e.Args.Contains("--disconnected"));
                    else await hardware.ShowFirstOutput();
                    RenderPreview(hardware, renderPath);
                    Shutdown();
                    return;
                }
                var preview = new MainWindow { DataContext = viewModel };
                RenderPreview(preview, renderPath);
                bindingLog?.Flush();
                Shutdown();
                return;
            }

#if HARDWARE_APP
            var window = new Views.HardwareWindow(Views.SignalModel.Example);
#else
            var window = new MainWindow { DataContext = viewModel };
#endif
            MainWindow = window;
            window.Show();
        }
        catch (Exception error)
        {
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "startup-error.log"),
                error.ToString());
            Shutdown(1);
        }
    }

    public static void SetTheme(bool dark)
    {
        var theme = new ResourceDictionary
        {
            Source = new Uri(dark ? "Themes/Dark.xaml" : "Themes/Light.xaml", UriKind.Relative),
        };

        var merged = Current.Resources.MergedDictionaries;
        if (merged.Count == 0)
        {
            merged.Add(theme);
        }
        else
        {
            merged[0] = theme;
        }

        foreach (Window window in Current.Windows)
        {
            if (window.Content is DependencyObject root)
            {
                InvalidateTree(root);
            }
        }
    }

    private static void InvalidateTree(DependencyObject node)
    {
        if (node is FrameworkElement element)
        {
            element.InvalidateVisual();
        }

        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            InvalidateTree(VisualTreeHelper.GetChild(node, i));
        }
    }

    private static string? ReadOption(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static void WriteSelfTest(string path)
    {
        SelfTestReport report = SelfTestRunner.Run();
        var builder = new StringBuilder();
        builder.AppendLine($"LzsCover self-test: {report.Summary}");
        builder.AppendLine($"elapsed: {report.ElapsedMilliseconds} ms");
        builder.AppendLine();
        foreach (SelfTestResult result in report.Results)
        {
            builder.AppendLine($"{(result.Passed ? "PASS" : "FAIL")}  {result.Name}");
            if (!result.Passed)
            {
                builder.AppendLine($"      {result.Detail}");
            }
        }

        FileInfo file = new(Path.GetFullPath(path));
        Directory.CreateDirectory(file.DirectoryName!);
        File.WriteAllText(file.FullName, builder.ToString(), new UTF8Encoding(true));
        Environment.ExitCode = report.AllPassed ? 0 : 1;
    }

    /// <summary>Drives the view model through both modes without a visible window.</summary>
    private static async Task RunSmokeAsync(string path)
    {
        var builder = new StringBuilder();
        int failures = 0;

        void Expect(bool condition, string what)
        {
            builder.AppendLine($"{(condition ? "ok  " : "FAIL")} {what}");
            if (!condition)
            {
                failures++;
            }
        }

        var viewModel = new MainViewModel();
#if !HARDWARE_APP
        viewModel.AutoPlay = false;
        await viewModel.RunAsync();
        Expect(viewModel.ImplicantsText == "3, 4" && viewModel.Comparison == null, "Покрытие 5×7");
#endif
        var hardware = new Views.HardwareWindow(Views.SignalModel.Example);
        await hardware.ShowFirstOutput();
        hardware.ToggleTheme();
        hardware.ToggleTheme();
        var probe=Views.SignalModel.Run(LzsCover.Core.IO.MatrixTextParser.Parse("01\n01\n11\n01").Matrix!,true);
        var pulses=probe.Where(f=>f.Cv).Take(2).ToArray();
        Expect(pulses[0].Upper.SequenceEqual(new ulong[]{3,1,1,0}) &&
            pulses[1].Upper.SequenceEqual(new ulong[]{3,3,1,1}) && pulses[1].Bottom==1,
            "Св: два нуля и единица, затем последний ноль и обрамление");
        Expect(probe.First(f=>f.Cn).Lower.SequenceEqual(new ulong[]{0,0,3,0}),
            "Сн: строка без нулей, маска кандидатов");
        Expect(probe.All(f=>!f.Caption.Contains('ξ') && !f.Caption.Contains('φ')), "Подписи тактов");
        Expect(hardware.FinalRows.SequenceEqual(new[] {3,0}), "Обрамление 5×7");
        Expect(Views.SignalModel.Run(Views.SignalModel.Example,false)[^1].Selected.SequenceEqual(new[]{3,1,2}), "Без MX");
        bool matches = true;
        for (int seed=0; seed<500; seed++)
        {
            var m=LzsCover.Core.Algorithms.MatrixGenerator.GenerateRandom(5,7,0.35,seed);
            foreach(bool linked in new[]{true,false})
            {
                var active=Enumerable.Range(0,m.Columns).ToHashSet();
                var rows=new List<int>();
                while(active.Count>0)
                {
                    int col=active.OrderBy(c=>Enumerable.Range(0,m.Rows).Count(r=>m[r,c])).ThenBy(c=>c).First();
                    int row=Enumerable.Range(0,m.Rows).Where(r=>m[r,col])
                        .OrderByDescending(r=>Enumerable.Range(0,m.Columns).Count(c=>(!linked||active.Contains(c))&&m[r,c])).First();
                    rows.Add(row);
                    active.RemoveWhere(c=>m[row,c]);
                }
                matches &= Views.SignalModel.Run(m,linked)[^1].Selected.SequenceEqual(rows);
            }
        }
        Expect(matches,"500 матриц, оба положения MX, сверка с прямым подсчётом");
        Expect(Views.SignalModel.Run(LzsCover.Core.Domain.CoverageMatrix.CreateEmpty(5,7),true)[^1].Selected.Length==0,"Пустой столбец");
        var file = new FileInfo(path);
        file.Directory!.Create();
        builder.Insert(0, $"LzsCover smoke: {(failures == 0 ? "ok" : $"{failures} failure(s)")}{Environment.NewLine}");
        File.WriteAllText(file.FullName, builder.ToString(), new UTF8Encoding(true));
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }

    private static TextWriterTraceListener? StartBindingTrace(string renderPath)
    {
        try
        {
            FileInfo file = new(Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(renderPath))!,
                "binding.log"));
            var listener = new TextWriterTraceListener(file.FullName);
            PresentationTraceSources.Refresh();
            PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
            PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
            return listener;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Renders the window off-screen to a PNG for design review.</summary>
    private static void RenderPreview(Window window, string path)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -20000;
        window.Top = -20000;
        window.Show();
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        var root = (FrameworkElement)window.Content;
        int width = Math.Max(1, (int)Math.Ceiling(root.ActualWidth));
        int height = Math.Max(1, (int)Math.Ceiling(root.ActualHeight));

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        FileInfo file = new(Path.GetFullPath(path));
        Directory.CreateDirectory(file.DirectoryName!);
        using FileStream stream = file.Create();
        encoder.Save(stream);
        window.Close();
    }
}
