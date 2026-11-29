using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Wipriss.App.Shell;

namespace Wipriss.App;

/// <summary>The "О программе" page and the contact links at the bottom of the sidebar.</summary>
public partial class SettingsWindow
{
    private static readonly (string Glyph, string Title, string Text)[] Features =
    [
        ("", "Скриншоты", "Область, весь экран или страница целиком со скроллом. Редактор внутри."),
        ("", "Таблицы XLSX и CSV", "Открыть, найти, поправить и сохранить без Excel."),
        ("", "Голосовой ввод", "Говорите, и текст печатается у курсора. Работает без интернета."),
        ("", "Буфер обмена", "Последние 20 копий, нужные можно закрепить."),
        ("", "Заметки", "Быстрая запись по горячей клавише."),
        ("", "Задачи и таймер", "Всегда под рукой на главном экране."),
        ("", "Конвертер картинок", "Формат, размер, вес файла и удаление фона."),
        ("", "Музыка", "Что сейчас играет и кнопки управления, для любой программы."),
        ("", "Агенты", "Чем заняты Claude Code и Codex и когда они ждут вас."),
        ("", "Порты", "Какая программа заняла порт и кнопка, чтобы её остановить."),
        ("", "Очистка и удаление программ", "Мусор и остатки программ. Удаляет только с вашего согласия."),
        ("", "Нагрузка и заряд", "Процессор, память, сеть и заряд мыши и наушников."),
    ];

    private static readonly (string Glyph, string Title, string Text)[] Privacy =
    [
        ("", "Данные остаются у вас", "Заметки, буфер обмена и настройки хранятся на компьютере в зашифрованном виде. Открыть их можно только под вашей учётной записью Windows."),
        ("", "Никто не следит", "Нет рекламы, регистрации и сбора статистики."),
        ("", "Голос никуда не уходит", "Речь распознаётся прямо на компьютере. Микрофон включён только во время записи."),
        ("", "Интернет только для дела", "Раз в день Wipriss спрашивает у GitHub, нет ли новой версии (это можно выключить). Скачивает только по вашей кнопке: обновление или модель для голоса. Каждый файл проверяется на подмену."),
        ("", "Пароли не попадают в историю", "То, что менеджер паролей пометил как секретное, буфер обмена не запоминает."),
    ];

    private void BuildAbout()
    {
        Header("О программе", null);

        var about = Card();
        about.Children.Add(Padded(new TextBlock
        {
            Text = "Wipriss — это островок вверху экрана, собранный из нескольких модулей. Он делает работу за компьютером "
                + "проще и избавляет от десятка отдельных программ, которые пришлось бы скачивать ради одной функции.",
            TextWrapping = TextWrapping.Wrap, LineHeight = 20,
        }));
        about.Children.Add(Divider());
        var free = Caption("Бесплатно, без рекламы, с открытым кодом (лицензия MIT).", "SubtleTextBrush");
        about.Children.Add(WithMargin(free, new Thickness(0, 10, 0, 11)));
        Section(null, about);

        // Two columns: the list is long, and it should be read at a glance.
        var features = new Grid { Margin = new Thickness(0, 6, 0, 6) };
        features.ColumnDefinitions.Add(new ColumnDefinition());
        features.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        features.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < Features.Length; i++)
        {
            if (i % 2 == 0) features.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var (glyph, title, text) = Features[i];
            var row = InfoRow(glyph, title, text);
            Grid.SetRow(row, i / 2);
            Grid.SetColumn(row, i % 2 * 2);
            features.Children.Add(row);
        }
        var featureCard = Card();
        featureCard.Children.Add(features);
        Section("Что умеет", featureCard, "Список будет пополняться.");

        var privacy = Card();
        for (int i = 0; i < Privacy.Length; i++)
        {
            if (i > 0) privacy.Children.Add(Divider());
            var (glyph, title, text) = Privacy[i];
            privacy.Children.Add(WithMargin(InfoRow(glyph, title, text), new Thickness(0, 11, 0, 11)));
        }
        Section("Приватность", privacy);

        var exit = Button("Выйти из Wipriss", "PlainButton", () => ExitRequested?.Invoke());
        exit.HorizontalAlignment = HorizontalAlignment.Left;
        exit.Margin = new Thickness(0, 24, 0, 0);
        Page.Children.Add(exit);
    }

    /// <summary>An icon cap with a title and one short line next to it.</summary>
    private FrameworkElement InfoRow(string glyph, string title, string text)
    {
        var words = new StackPanel();
        words.Children.Add(new TextBlock { Text = title, Style = St("RowTitle"), FontWeight = FontWeights.SemiBold });
        words.Children.Add(WithMargin(Caption(text, "SubtleTextBrush"), new Thickness(0, 2, 0, 0)));

        var cap = new ContentControl { Style = St("Socket"), Content = glyph, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 11, 0) };
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
        DockPanel.SetDock(cap, Dock.Left);
        row.Children.Add(cap);
        row.Children.Add(words);
        return row;
    }

    private void OnInstagram(object sender, RoutedEventArgs e) => OpenLink("https://www.instagram.com/deskezz.exe");

    private void OnTelegram(object sender, RoutedEventArgs e) => OpenLink("https://t.me/dessguides");

    /// <summary>Opens a fixed address in the default browser. Wipriss itself sends nothing.</summary>
    private static void OpenLink(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { CrashLog.Write(ex); }
    }
}
