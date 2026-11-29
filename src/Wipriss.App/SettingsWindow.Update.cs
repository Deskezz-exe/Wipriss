using System.Windows;
using System.Windows.Controls;
using Wipriss.App.Update;

namespace Wipriss.App;

/// <summary>The "Обновления" section of the general page.</summary>
public partial class SettingsWindow
{
    private Action? _refreshUpdate;

    private void OnUpdateChanged() => _refreshUpdate?.Invoke();

    private void BuildUpdates()
    {
        var card = Card();
        if (!UpdateService.IsInstalled)
        {
            card.Children.Add(Padded(Caption("Эта копия Wipriss запущена не из установщика, поэтому сама не обновляется.", "SubtleTextBrush")));
            Section("Обновления", card);
            return;
        }

        card.Children.Add(Toggle("Искать новые версии", "Раз в день и после включения компьютера. Без вашего согласия ничего не скачивается.",
            _store.Current.CheckForUpdates, _updates.SetAutomatic));
        card.Children.Add(Divider());

        var title = new TextBlock { Style = St("RowTitle") };
        var status = WithMargin(Caption("", "SubtleTextBrush"), new Thickness(0, 2, 0, 0));
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(title);
        words.Children.Add(status);

        var main = Button("", "PlainButton", UpdateButtonClicked);
        main.VerticalAlignment = VerticalAlignment.Center;
        main.Margin = new Thickness(12, 0, 0, 0);
        var row = new DockPanel();
        DockPanel.SetDock(main, Dock.Right);
        row.Children.Add(main);
        row.Children.Add(words);
        card.Children.Add(Padded(row));
        Section("Обновления", card);

        void Refresh()
        {
            var found = _updates.Found;
            title.Text = found is null ? $"Версия {UpdateService.CurrentVersion}" : $"Есть версия {found.Version}";
            status.Text = _updates.Problem ?? _updates.Stage switch
            {
                UpdateStage.Checking => "Проверяю…",
                UpdateStage.Downloading => $"Скачиваю: {_updates.Percent}%",
                UpdateStage.Ready => "Скачано и проверено.",
                UpdateStage.Installing => "Устанавливаю. Островок сейчас перезапустится.",
                _ when found is not null => $"У вас {UpdateService.CurrentVersion}.",
                _ => LastChecked(_store.Current.LastUpdateCheck),
            };
            status.Foreground = Brush(_updates.Problem is null ? "SubtleTextBrush" : "WarnBrush");
            main.Content = _updates.Stage switch
            {
                UpdateStage.Downloading => "Отмена",
                UpdateStage.Ready => "Продолжить",
                _ => found is null ? "Проверить" : "Обновить",
            };
            main.IsEnabled = _updates.Stage is not (UpdateStage.Checking or UpdateStage.Installing);
        }
        _refreshUpdate = Refresh;
        Refresh();
    }

    private void UpdateButtonClicked()
    {
        switch (_updates.Stage)
        {
            case UpdateStage.Downloading: _updates.Cancel(); break;
            case UpdateStage.Ready: _updates.Continue(); break;
            case UpdateStage.Idle when _updates.Found is null: _ = _updates.CheckAsync(); break;
            case UpdateStage.Idle: _ = _updates.InstallAsync(); break;
        }
    }

    private static string LastChecked(DateTimeOffset? when)
    {
        if (when is not { } time) return "Ещё не проверялась.";
        var local = time.ToLocalTime();
        string day = local.Date == DateTime.Today ? "сегодня" : local.Date == DateTime.Today.AddDays(-1) ? "вчера" : local.ToString("dd.MM.yyyy");
        return $"Это последняя версия. Проверено {day} в {local:HH:mm}.";
    }
}
