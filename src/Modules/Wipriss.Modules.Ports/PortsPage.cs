using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Wipriss.Core;
using Wipriss.Core.Modules;
using Wipriss.Core.Text;
using Wipriss.Core.Ui;
using Wipriss.ProcessTools;

namespace Wipriss.Modules.Ports;

/// <summary>
/// The ports tab inside the open island: one line per port your programs opened, "localhost:5173 · project · who
/// started it", a stop button in front of each. What looks wrong goes on top in amber with its reasons. Windows,
/// services and other users never show up, so nothing here can take the system down. Refreshes every 2 seconds only
/// while the tab is shown.
/// </summary>
internal sealed class PortsPage : Border
{
    private const double RowHeight = 50, RowGap = 6;
    private static readonly FontFamily Mono = new("Cascadia Mono, Consolas");
    private static readonly Brush ClaudeBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x57)));

    private readonly PortCollector _collector;
    private readonly StackPanel _rows = new();
    private readonly TextBlock _count;
    private readonly TextBlock _empty;
    private readonly TextBlock _status;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<string, ImageSource?> _icons = new(StringComparer.OrdinalIgnoreCase);
    private List<OpenPort> _items = [];
    private string? _asking;          // the row whose stop is being confirmed
    private IReadOnlyList<ProcessRef>? _needAdmin;
    private bool _loaded, _busy, _hasData;

    public PortsPage(PortCollector collector)
    {
        _collector = collector;
        Background = HomeLook.CardFill;
        BorderBrush = HomeLook.CardEdge;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(HomeLook.CardRadius);
        Padding = new Thickness(16, 12, 12, 12);

        var root = new DockPanel();
        Child = root;

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);
        _count = HomeLook.Text("", 12, PillLook.Subtle);
        _count.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(_count, Dock.Right);
        head.Children.Add(_count);
        var icon = HomeLook.Glyph("", 13, PillLook.Blue);
        icon.Margin = new Thickness(0, 1, 9, 0);
        DockPanel.SetDock(icon, Dock.Left);
        head.Children.Add(icon);
        head.Children.Add(HomeLook.Text("Порты ваших программ", 13.5, bold: true));

        _status = HomeLook.Text("", 12, PillLook.Subtle);
        _status.Margin = new Thickness(2, 8, 0, 0);
        _status.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_status);

        var list = new Grid();
        list.Children.Add(new ScrollViewer
        {
            Content = _rows,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        });
        _empty = HomeLook.Text("Ваши программы сейчас не открыли ни одного порта.\nWindows и службы здесь не показываются.", 13, PillLook.Subtle);
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.TextAlignment = TextAlignment.Center;
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Visibility = Visibility.Collapsed;
        list.Children.Add(_empty);
        root.Children.Add(list);

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => _ = Refresh();
        Loaded += (_, _) =>
        {
            _loaded = true;
            _ = Refresh();
            _timer.Start();
        };
        Unloaded += (_, _) =>
        {
            _loaded = false;
            _timer.Stop();
            _icons.Clear();
            _rows.Children.Clear();
        };
    }

    private async Task Refresh()
    {
        if (_busy || !_loaded) return;
        _busy = true;
        try
        {
            var items = await Task.Run(_collector.Collect);
            if (_loaded) Show(items);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Show(List<OpenPort> items)
    {
        bool same = _hasData && items.Count == _items.Count && items.Zip(_items).All(p => SameLook(p.First, p.Second));
        _hasData = true;
        _items = items;
        if (_asking is not null && items.All(i => i.Key != _asking)) { _asking = null; _needAdmin = null; }
        if (!same) Fill();
        LoadIcons();
    }

    private static bool SameLook(OpenPort a, OpenPort b) =>
        a.Key == b.Key && a.Name == b.Name && a.Project == b.Project && a.Starter == b.Starter
        && a.Verdict.Score == b.Verdict.Score && a.OpenToNetwork == b.OpenToNetwork;

    private void Fill()
    {
        _rows.Children.Clear();
        string? section = null;
        foreach (var item in _items)
        {
            string here = item.IsSuspicious ? "Проверьте" : item.IsDev ? "Серверы и проекты" : "Программы";
            if (here != section)
            {
                var title = HomeLook.Text(here, 11.5, item.IsSuspicious ? PillLook.Amber : PillLook.Faint, bold: true);
                title.Margin = new Thickness(4, _rows.Children.Count == 0 ? 0 : 10, 0, 6);
                _rows.Children.Add(title);
                section = here;
            }
            var row = Row(item);
            row.Margin = new Thickness(0, 0, 4, RowGap);
            _rows.Children.Add(row);
        }

        int count = _items.Count;
        _count.Text = count == 0 ? "" : RuText.Count(count, "порт", "порта", "портов");
        _empty.Visibility = _hasData && count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>"localhost:5173 │ project · what · who │ stop", or the stop question in its place.</summary>
    private Border Row(OpenPort item)
    {
        var level = item.Verdict.Level;
        var accent = level == ThreatLevel.High ? PillLook.Red : PillLook.Amber;
        var row = new Border
        {
            MinHeight = RowHeight,
            CornerRadius = new CornerRadius(12),
            Background = HomeLook.Raised,
            Padding = new Thickness(12, 7, 8, 7),
            Tag = item.Key,
        };
        if (item.IsSuspicious)
        {
            row.BorderBrush = accent;
            row.BorderThickness = new Thickness(1);
        }
        var normal = row.Background;
        row.MouseEnter += (_, _) => row.Background = HomeLook.Hover;
        row.MouseLeave += (_, _) => row.Background = normal;

        var grid = new Grid();
        row.Child = grid;
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // The program's icon.
        var iconBox = new Border { Width = 20, Height = 20, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        iconBox.Child = item.Path is { } p && _icons.TryGetValue(p, out var img) && img is not null
            ? new Image { Source = img, Width = 20, Height = 20 }
            : HomeLook.Glyph(item.Kind is ProcessKind.Docker or ProcessKind.Wsl ? "" : "", 13, PillLook.Subtle);
        grid.Children.Add(iconBox);

        // The address: what you type in the browser. A click opens it.
        var address = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(address, 1);
        var addr = HomeLook.Text($"localhost:{item.Port.ToString(CultureInfo.InvariantCulture)}", 13.5, bold: true);
        addr.FontFamily = Mono;
        addr.Cursor = System.Windows.Input.Cursors.Hand;
        addr.ToolTip = "Открыть в браузере";
        addr.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenInBrowser(item.Port); };
        address.Children.Add(addr);
        if (item.OpenToNetwork)
        {
            var net = HomeLook.Text("виден в сети", 11, PillLook.Faint);
            net.ToolTip = "Порт принимает подключения и с других компьютеров, не только с этого ПК";
            address.Children.Add(net);
        }
        grid.Children.Add(address);

        // Who and what.
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) };
        Grid.SetColumn(body, 2);
        body.Children.Add(HomeLook.Text(item.Project ?? item.Name, 13.5));
        var sub = HomeLook.Text(Subline(item), 11.5, item.IsSuspicious ? accent : PillLook.Subtle);
        sub.Margin = new Thickness(0, 2, 0, 0);
        sub.ToolTip = item.Path;
        body.Children.Add(sub);
        grid.Children.Add(body);

        // Stop, or the question.
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(right, 3);
        grid.Children.Add(right);
        if (_asking != item.Key)
        {
            // Who started it, and the warning with its reasons.
            if (item.IsSuspicious)
            {
                var chip = Chip(level == ThreatLevel.High ? "опасно" : "подозрительно", accent);
                chip.Margin = new Thickness(0, 0, 8, 0);
                chip.ToolTip = string.Join("\n", item.Verdict.Reasons.Select(r => "• " + r.Text));
                right.Children.Add(chip);
            }
            if (PortOwner.StarterText(item.Starter) is { } who)
            {
                var chip = Chip(who, item.Starter == Starter.ClaudeCode ? ClaudeBrush : item.Starter == Starter.Codex ? PillLook.Text : PillLook.Subtle);
                chip.Margin = new Thickness(0, 0, 10, 0);
                chip.ToolTip = item.Starter == Starter.Terminal ? "Запущен из терминала или редактора" : $"Запустил агент {who}";
                right.Children.Add(chip);
            }
        }
        if (_asking == item.Key) Ask(item, right, sub);
        else if (ProcessGuard.WhyNotStop(item.Kind) is { } why)
        {
            var locked = HomeLook.Glyph("", 12, PillLook.Faint);
            locked.Width = 30;
            locked.ToolTip = why;
            right.Children.Add(locked);
        }
        else
        {
            var stop = HomeLook.Button(HomeLook.Glyph("", 11, PillLook.Red), 30, 30, () =>
            {
                _asking = item.Key;
                _needAdmin = null;
                Fill();
            }, "Остановить программу и освободить порт", fill: HomeLook.CardFill, radius: 9);
            right.Children.Add(stop);
        }
        return row;
    }

    private static string Subline(OpenPort item)
    {
        if (item.IsSuspicious && item.Verdict.Reasons.FirstOrDefault() is { } top) return top.Text;
        var parts = new List<string>();
        if (item.Project is not null) parts.Add(item.Name);
        if (item.Process is { } p)
        {
            parts.Add(p.Name);
            if (p.CreateTime > 0) parts.Add(RuText.Age(DateTime.UtcNow - p.StartedUtc));
        }
        return string.Join(" · ", parts);
    }

    private void Ask(OpenPort item, StackPanel right, TextBlock sub)
    {
        if (_needAdmin is not null)
        {
            sub.Text = "Запущена от имени администратора: Windows спросит разрешение";
            right.Children.Add(TextButton("Разрешить", PillLook.Red, () => _ = StopElevated(item)));
        }
        else
        {
            int children = item.Process is { } owner ? ProcessTree.WithDescendants(_collector.LastSnapshot, [owner]).Count - 1 : 0;
            sub.Text = children > 0
                ? $"Остановить вместе с {RuText.Count(children, "дочерним процессом", "дочерними процессами", "дочерними процессами")}?"
                : $"Остановить «{item.Name}»? Порт {item.Port} освободится.";
            if (item.Launcher is { } launcher && item.LauncherCommand is { } command)
                right.Children.Add(TextButton($"С «{Shorten(command)}»", PillLook.Red, () => _ = StopTree(item, launcher),
                    "Остановить и то, что его запустило: иначе сервер может подняться снова"));
            right.Children.Add(TextButton("Остановить", PillLook.Red, () => { if (item.Process is { } o) _ = StopTree(item, o); }));
        }
        right.Children.Add(TextButton("Отмена", PillLook.Subtle, () => { _asking = null; _needAdmin = null; Fill(); }));
    }

    private static string Shorten(string s) => s.Length > 18 ? s[..17] + "…" : s;

    /// <summary>Stops a process with everything it started (otherwise npm or a watcher may start the server again).</summary>
    private async Task StopTree(OpenPort item, ProcessEntry root)
    {
        var targets = ProcessTree.WithDescendants(_collector.LastSnapshot, [root]).Select(p => p.Ref).ToList();
        try
        {
            var report = await Task.Run(() => ProcessStopper.StopAll(targets));
            if (report.NeedAdmin.Count > 0)
            {
                _needAdmin = report.NeedAdmin;
                Fill();
                return;
            }
            _asking = null;
            await ReportPort(item.Port, report.Refused + report.Failed);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            _asking = null;
            Fill();
            ShowStatus("Не получилось остановить. Подробности в журнале ошибок.", PillLook.Red);
        }
    }

    private async Task StopElevated(OpenPort item)
    {
        if (_needAdmin is not { } targets) return;
        (int Stopped, int NotStopped)? result;
        // The UAC prompt takes the focus: the island must stay open meanwhile.
        using (IslandKeyboard.Take())
            result = await ElevatedStop.RunAsync(targets);
        _asking = null;
        _needAdmin = null;
        if (result is null)
        {
            Fill();
            ShowStatus("Отменено: в окне Windows не дали разрешения.", PillLook.Amber);
        }
        else await ReportPort(item.Port, result.Value.NotStopped);
    }

    /// <summary>Checks the port again after a short pause and says plainly whether it is free now.</summary>
    private async Task ReportPort(int port, int notStopped)
    {
        await Task.Delay(400);
        var items = await Task.Run(_collector.Collect);
        if (!_loaded) return;
        _items = items;
        Fill();
        var holder = items.FirstOrDefault(i => i.Port == port);
        if (holder is null) ShowStatus($"Порт {port} свободен.", PillLook.Green);
        else if (notStopped > 0) ShowStatus($"Порт {port} занят: часть процессов защищена или недоступна.", PillLook.Red);
        else ShowStatus($"Порт {port} снова занят: его открыл «{holder.Name}».", PillLook.Amber);
    }

    private void ShowStatus(string text, Brush brush)
    {
        _status.Text = text;
        _status.Foreground = brush;
        _status.Visibility = Visibility.Visible;
    }

    private void LoadIcons()
    {
        var paths = _items.Select(i => i.Path).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => !_icons.ContainsKey(p)).ToList();
        if (paths.Count == 0) return;
        foreach (string path in paths) _icons[path] = null; // loading; don't ask twice

        Task.Run(() => paths.Select(p => (Path: p, Icon: FileIcons.For(p))).ToList())
            .ContinueWith(task =>
            {
                if (!task.IsCompletedSuccessfully) { ErrorLog.Write(task.Exception); return; }
                if (!_loaded) return;
                foreach (var (path, icon) in task.Result) _icons[path] = icon;
                Fill();
            }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private static void OpenInBrowser(int port)
    {
        try { Process.Start(new ProcessStartInfo($"http://localhost:{port.ToString(CultureInfo.InvariantCulture)}/") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    private static Border Chip(string text, Brush brush)
    {
        var c = brush is SolidColorBrush s ? s.Color : Colors.Gray;
        return new Border
        {
            Child = HomeLook.Text(text, 11.5, brush),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(8, 2, 8, 3),
            Background = Frozen(new SolidColorBrush(Color.FromArgb(0x24, c.R, c.G, c.B))),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private static Border TextButton(string text, Brush brush, Action click, string? tip = null)
    {
        var label = HomeLook.Text(text, 12, brush);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Margin = new Thickness(10, 0, 10, 0);
        var b = HomeLook.Button(label, double.NaN, 28, click, tip, fill: HomeLook.CardFill, radius: 9);
        b.Margin = new Thickness(6, 0, 0, 0);
        return b;
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
