using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wipriss.Core.Ui;

namespace Wipriss.App.Update;

/// <summary>
/// "A new version is out" in the bottom-right corner: what is new, "Обновить" and "Позже", then the download.
/// Never takes focus. Unanswered, it goes away by itself and comes back with the next day's check.
/// </summary>
public partial class UpdateToast : Window
{
    private static readonly TimeSpan OfferTime = TimeSpan.FromSeconds(40), InfoTime = TimeSpan.FromSeconds(7);

    private readonly UpdateService? _updates;
    private readonly DispatcherTimer _hide;
    private bool _closing;

    /// <summary>Offers the version <paramref name="updates"/> found.</summary>
    internal UpdateToast(UpdateService updates) : this(OfferTime)
    {
        _updates = updates;
        _updates.Changed += Refresh;
        Refresh();
    }

    /// <summary>"Updated": shown once by the new version.</summary>
    internal UpdateToast(string version) : this(InfoTime)
    {
        TitleText.Text = $"Wipriss обновлён до {version}";
        SubText.Text = "Что нового, написано на странице релизов GitHub.";
        Buttons.Visibility = Visibility.Collapsed;
    }

    private UpdateToast(TimeSpan time)
    {
        InitializeComponent();
        _hide = new DispatcherTimer { Interval = time };
        _hide.Tick += (_, _) => { if (CanHide) FadeOut(); };
        MouseEnter += (_, _) => _hide.Stop();
        MouseLeave += (_, _) => _hide.Start();
    }

    /// <summary>A running download stays in sight.</summary>
    private bool CanHide => _updates is null || (_updates.Stage == UpdateStage.Idle && _updates.Problem is null);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeWindowStyle.NoActivateToolWindow(this);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Place();
        SizeChanged += (_, _) => Place();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
        Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        _hide.Start();
    }

    /// <summary>Bottom-right of the main screen, above the taskbar.</summary>
    private void Place()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 8;
        Top = area.Bottom - ActualHeight - 8;
    }

    private void Refresh()
    {
        if (_updates is null || _closing) return;
        if (_updates.Found is not { } found) { FadeOut(); return; }

        TitleText.Text = $"Вышла версия {found.Version}";
        string size = $"{Math.Max(1, (found.Size + (1 << 19)) >> 20)} МБ";
        SubText.Text = _updates.Stage switch
        {
            UpdateStage.Downloading => $"Скачиваю: {_updates.Percent}%",
            UpdateStage.Ready => "Скачано и проверено.",
            UpdateStage.Installing => "Устанавливаю. Островок сейчас перезапустится.",
            _ => $"У вас {UpdateService.CurrentVersion}. Скачать {size} и обновить?",
        };

        if (Notes.Children.Count == 0)
            foreach (var line in found.Notes) Notes.Children.Add(NoteLine(line));
        Notes.Visibility = Notes.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        Track.Visibility = _updates.Stage == UpdateStage.Idle || _updates.Stage == UpdateStage.Checking ? Visibility.Collapsed : Visibility.Visible;
        Bar.Width = 308 * (_updates.Stage == UpdateStage.Downloading ? _updates.Percent : 100) / 100.0;

        ProblemText.Text = _updates.Problem ?? "";
        ProblemText.Visibility = _updates.Problem is null ? Visibility.Collapsed : Visibility.Visible;

        Buttons.Visibility = _updates.Stage == UpdateStage.Installing ? Visibility.Collapsed : Visibility.Visible;
        LaterButton.Content = _updates.Stage == UpdateStage.Idle ? "Позже" : "Отмена";
        MainButton.Visibility = _updates.Stage == UpdateStage.Downloading ? Visibility.Collapsed : Visibility.Visible;
        MainButton.Content = _updates.Stage == UpdateStage.Ready ? "Продолжить" : _updates.Problem is null ? "Обновить" : "Повторить";
    }

    private UIElement NoteLine(string text)
    {
        var dot = new TextBlock { Text = "•", Style = (Style)FindResource("Caption"), Width = 12 };
        var words = new TextBlock { Text = text, Style = (Style)FindResource("Caption") };
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        DockPanel.SetDock(dot, Dock.Left);
        row.Children.Add(dot);
        row.Children.Add(words);
        return row;
    }

    private void Main_Click(object sender, RoutedEventArgs e)
    {
        if (_updates is null) return;
        if (_updates.Stage == UpdateStage.Ready) _updates.Continue();
        else _ = _updates.InstallAsync();
    }

    private void Later_Click(object sender, RoutedEventArgs e)
    {
        if (_updates is null) return;
        if (_updates.Stage == UpdateStage.Idle) _updates.Postpone();
        else _updates.Cancel();
        FadeOut();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        // The cross hides the window; a running download goes on and the window is in settings.
        FadeOut();
    }

    private void FadeOut()
    {
        if (_closing) return;
        _closing = true;
        _hide.Stop();
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180));
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }

    protected override void OnClosed(EventArgs e)
    {
        _hide.Stop();
        if (_updates is not null) _updates.Changed -= Refresh;
        base.OnClosed(e);
    }
}
