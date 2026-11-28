using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Wipriss.Core.Ui;

namespace Wipriss.Modules.Cleaner;

/// <summary>
/// The "Прочее" tab inside the island: big tiles for the tools that open their own window. Today the junk cleaner
/// and the program remover, each in a separate window so one never gets in the other's way.
/// </summary>
internal sealed class MorePage : Border
{
    public MorePage(CleanerModule module)
    {
        Background = HomeLook.CardFill;
        BorderBrush = HomeLook.CardEdge;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(HomeLook.CardRadius);
        Padding = new Thickness(16, 12, 16, 16);

        var root = new DockPanel();
        Child = root;
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(head, Dock.Top);
        var icon = HomeLook.Glyph("", 13, PillLook.Blue);
        icon.Margin = new Thickness(0, 1, 9, 0);
        DockPanel.SetDock(icon, Dock.Left);
        head.Children.Add(icon);
        head.Children.Add(HomeLook.Text("Прочее", 13.5, bold: true));
        root.Children.Add(head);

        var tiles = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        tiles.Children.Add(Tile("", "Очистка", CleanSummary(module), "Мусор, кэши и остатки программ на дисках",
            () => module.OpenWindow(programs: false)));
        tiles.Children.Add(Tile("", "Удаление программ", "вместе с остатками", "Установленные программы: удалить и убрать то, что от них осталось",
            () => module.OpenWindow(programs: true)));
        root.Children.Add(tiles);
    }

    private static string CleanSummary(CleanerModule module)
    {
        try { return module.Summary; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Core.ErrorLog.Write(ex); return ""; }
    }

    /// <summary>A square-ish tile: the glyph on a round plate, the name and a short line under it.</summary>
    private static Border Tile(string glyph, string title, string note, string tip, Action open)
    {
        var plate = new Border
        {
            Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = HomeLook.CardFill,
            HorizontalAlignment = HorizontalAlignment.Left, Child = HomeLook.Glyph(glyph, 19, PillLook.Text),
        };
        var text = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        text.Children.Add(HomeLook.Text(title, 14, bold: true));
        var sub = HomeLook.Text(note, 12, PillLook.Subtle);
        sub.Margin = new Thickness(0, 3, 0, 0);
        text.Children.Add(sub);

        var content = new StackPanel();
        content.Children.Add(plate);
        content.Children.Add(text);

        var tile = new Border
        {
            Width = 200, Height = 150, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(16),
            CornerRadius = new CornerRadius(14), Background = HomeLook.Raised, Cursor = Cursors.Hand, ToolTip = tip,
            Child = content,
        };
        var scale = new ScaleTransform(1, 1);
        tile.RenderTransformOrigin = new Point(0.5, 0.5);
        tile.RenderTransform = scale;
        tile.MouseEnter += (_, _) => tile.Background = HomeLook.Hover;
        tile.MouseLeave += (_, _) => { tile.Background = HomeLook.Raised; scale.ScaleX = scale.ScaleY = 1; };
        tile.MouseLeftButtonDown += (_, e) => { scale.ScaleX = scale.ScaleY = 0.97; e.Handled = true; };
        tile.MouseLeftButtonUp += (_, e) =>
        {
            scale.ScaleX = scale.ScaleY = 1;
            e.Handled = true;
            open();
        };
        return tile;
    }
}
