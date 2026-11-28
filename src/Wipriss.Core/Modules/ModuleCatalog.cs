namespace Wipriss.Core.Modules;

/// <summary>All modules Wipriss knows about, in the order the island shows them.</summary>
public static class ModuleCatalog
{
    public static IReadOnlyList<ModuleInfo> All { get; } =
    [
        new("notes",      "Заметки",     "", "Быстрые заметки по горячей клавише", 1, ModulePlace.Background),
        new("clipboard",  "Буфер",       "", "Последние 20 копирований и заметки рядом", 1),
        new("ports",      "Порты",       "", "Какие порты открыли ваши программы и агенты", 2),
        new("capture",    "Скриншоты",   "", "Снимок экрана по горячей клавише", 3, ModulePlace.Background),
        new("converter",  "Конвертер",   "", "Формат, размер и фон картинок", 4, ModulePlace.Background),
        new("reader",     "Таблицы",   "", "XLSX, CSV и другие таблицы", 5, ModulePlace.Background),
        new("dictation",  "Голос",       "", "Говорите, и текст печатается сам", 6, ModulePlace.Background),
        new("cleaner",    "Прочее",      "", "Очистка мусора и удаление программ", 7),
        new("agents",     "Агенты",        "", "Чем заняты Claude Code и Codex", 8, ModulePlace.Card),
        new("media",      "Сейчас играет", "", "Музыка и видео из любых программ", 8, ModulePlace.Card),
        new("timer",      "Таймер",        "", "Простой таймер: 5, 15 или 25 минут", 9, ModulePlace.Card),
        new("todo",       "Задачи",        "", "Список дел над таймером", 9, ModulePlace.Card),
        new("load",     "Нагрузка",      "", "Процессор, видеокарта, память и сеть", 9, ModulePlace.Pill),
        new("batteries",  "Батареи",       "", "Заряд мыши, клавиатуры и наушников", 9, ModulePlace.Pill),
    ];

    public static ModuleInfo Get(string id) =>
        All.FirstOrDefault(m => m.Id == id) ?? throw new ArgumentException($"Unknown module '{id}'.", nameof(id));
}
