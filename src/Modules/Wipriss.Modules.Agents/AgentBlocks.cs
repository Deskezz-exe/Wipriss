using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Wipriss.Core.Text;
using Wipriss.Core.Ui;

namespace Wipriss.Modules.Agents;

/// <summary>
/// The agents on the home screen, in one card as tall as the timer next to it: a line per agent (logo, name, what it
/// does now, a status chip; a click brings its window forward) and, at the bottom, Claude's usage limits for the
/// 5-hour window and the week. The limits are the last ones Claude Code reported, so they stay while it is closed.
/// </summary>
internal sealed class AgentBlocks : Border
{
    private static readonly Brush ClaudeBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x57)));

    public AgentBlocks(AgentsModule module)
    {
        Background = HomeLook.CardFill;
        BorderBrush = HomeLook.CardEdge;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(HomeLook.CardRadius);
        Padding = new Thickness(12, 10, 14, 12);

        var root = new DockPanel();
        Child = root;

        var limits = Limits(module.Limits, HookSetup.ClaudeInstalled);
        DockPanel.SetDock(limits, Dock.Bottom);
        root.Children.Add(limits);

        var rows = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        var agents = module.HomeAgents(DateTime.Now);
        for (int i = 0; i < agents.Count; i++)
        {
            var row = Row(agents[i]);
            if (i > 0) row.Margin = new Thickness(0, 4, 0, 0);
            rows.Children.Add(row);
        }
        root.Children.Add(rows);
    }

    private static Border Row(AgentView agent)
    {
        var (text, brush) = agent.Status switch
        {
            AgentStatus.Working => ("работает", PillLook.Blue),
            AgentStatus.Waiting => ("ждёт ответа", PillLook.Amber),
            AgentStatus.Idle => ("простаивает", PillLook.Green),
            _ => ("неактивен", PillLook.Faint),
        };

        var row = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4, 3, 4, 3),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = "Открыть окно агента",
        };
        row.MouseEnter += (_, _) => row.Background = HomeLook.Hover;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;

        var line = new DockPanel();
        row.Child = line;

        var logo = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = HomeLook.Raised, Margin = new Thickness(0, 0, 10, 0),
            Child = AgentPill.Logo(agent.Agent, agent.Agent == "claude" ? ClaudeBrush : PillLook.Text, 13),
        };
        DockPanel.SetDock(logo, Dock.Left);
        line.Children.Add(logo);

        // Status chip on the right: a dot and the word, on a faint fill of its colour.
        var chip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var dot = new Ellipse { Width = 7, Height = 7, Fill = brush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 6, 0) };
        if (agent.Status == AgentStatus.Waiting) dot.BeginAnimation(OpacityProperty, AgentPill.Pulse(0.8));
        chip.Children.Add(dot);
        chip.Children.Add(HomeLook.Text(text, 11.5, agent.Status == AgentStatus.Inactive ? PillLook.Subtle : brush));
        var chipBox = new Border
        {
            Child = chip, CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 9, 3),
            Background = Tint(brush), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
        };
        DockPanel.SetDock(chipBox, Dock.Right);
        line.Children.Add(chipBox);

        var name = HomeLook.Text(AgentPill.AgentName(agent.Agent), 13.5, bold: true);
        DockPanel.SetDock(name, Dock.Left);
        line.Children.Add(name);

        // What it does now: only while it works, after the name.
        var note = HomeLook.Text(agent.Status == AgentStatus.Working ? agent.Doing : "", 12, PillLook.Subtle);
        note.Margin = new Thickness(8, 1, 0, 0);
        note.ToolTip = note.Text.Length > 0 ? note.Text : null;
        line.Children.Add(note);

        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (!AgentWindows.Focus(agent.Agent)) note.Text = "окно не найдено";
        };
        return row;
    }

    /// <summary>Two meters side by side: "5 часов" and "Неделя", the share used and when it resets.</summary>
    private static FrameworkElement Limits(SavedLimits? saved, bool claudeInstalled)
    {
        if (saved is null)
        {
            string why = !claudeInstalled ? ""
                : HookSetup.ClaudeLimitsAvailable() ? "Лимиты Claude появятся после первого ответа Claude Code в терминале"
                : "Лимиты не видны: у Claude Code своя строка состояния";
            var hint = HomeLook.Text(why, 11.5, PillLook.Faint);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(4, 8, 0, 0);
            hint.Visibility = why.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            return hint;
        }

        var now = DateTime.UtcNow;
        var grid = new Grid { Margin = new Thickness(4, 10, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var five = Meter("5 часов", UsageStore.Window(saved.FiveHour, saved.FiveHourResets, now), shortReset: true);
        var week = Meter("Неделя", UsageStore.Window(saved.Week, saved.WeekResets, now), shortReset: false);
        Grid.SetColumn(week, 2);
        grid.Children.Add(five);
        grid.Children.Add(week);
        var age = DateTime.UtcNow - saved.At;
        grid.ToolTip = age < TimeSpan.FromMinutes(2) ? "Лимиты подписки Claude, обновлены только что"
            : $"Лимиты подписки Claude, обновлены {RuText.Age(age)} назад: Claude Code сообщает их, пока работает";
        return grid;
    }

    private static StackPanel Meter(string title, (double? Used, DateTime? Resets) window, bool shortReset)
    {
        var box = new StackPanel();
        var head = new DockPanel();
        string pct = window.Used is { } u ? Math.Round(u).ToString(CultureInfo.InvariantCulture) + "%" : "—";
        var value = HomeLook.Text(pct, 12, PillLook.Text, bold: true);
        DockPanel.SetDock(value, Dock.Right);
        head.Children.Add(value);
        string reset = window.Resets is { } at ? ResetText(at.ToLocalTime(), shortReset) : "";
        head.Children.Add(HomeLook.Text(reset.Length > 0 ? $"{title} · {reset}" : title, 11.5, PillLook.Subtle));
        box.Children.Add(head);

        double used = window.Used ?? 0;
        var fill = used >= 90 ? PillLook.Red : used >= 70 ? PillLook.Amber : PillLook.Blue;
        var bar = HomeLook.Bar(4, fill, out var scale);
        scale.ScaleX = Math.Clamp(used / 100, 0, 1);
        bar.Margin = new Thickness(0, 5, 0, 0);
        box.Children.Add(bar);
        return box;
    }

    /// <summary>"до 18:40" for the 5-hour window; "до пт 10:00" for the week.</summary>
    private static string ResetText(DateTime local, bool shortReset)
    {
        var ru = CultureInfo.GetCultureInfo("ru-RU");
        if (local <= DateTime.Now) return "обновится";
        return shortReset || local.Date == DateTime.Today
            ? "до " + local.ToString("HH:mm", ru)
            : "до " + local.ToString("ddd HH:mm", ru);
    }

    private static Brush Tint(Brush brush)
    {
        var c = brush is SolidColorBrush s ? s.Color : Colors.Gray;
        return Frozen(new SolidColorBrush(Color.FromArgb(0x22, c.R, c.G, c.B)));
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
