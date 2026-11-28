namespace Wipriss.ProcessTools;

/// <summary>Everything known about a program that holds a port open.</summary>
public sealed record ProcessFacts
{
    /// <summary>Full path of the program file. Null when Windows won't say.</summary>
    public string? Path { get; init; }

    /// <summary>File name, for example "notepad.exe".</summary>
    public required string FileName { get; init; }

    public bool InWindowsFolder { get; init; }
    public FileSignature? Signature { get; init; }

    /// <summary>File name of the program that started it, if that one still runs.</summary>
    public string? ParentName { get; init; }

    /// <summary>Started from a terminal, an editor or an agent: someone at this PC asked for it.</summary>
    public bool StartedByYou { get; init; }

    /// <summary>The ports it waits on.</summary>
    public IReadOnlyList<int> ListenPorts { get; init; } = [];

    /// <summary>It accepts connections from other computers, not only from this PC.</summary>
    public bool OpenToNetwork { get; init; }

    /// <summary>Its connections to other computers right now.</summary>
    public IReadOnlyList<ConnectionEntry> Connections { get; init; } = [];
}

/// <summary>One reason, with how much it adds to suspicion (negative means it adds trust).</summary>
public sealed record Finding(int Weight, string Text);

public enum ThreatLevel { None, Suspicious, High }

public sealed record Verdict(int Score, IReadOnlyList<Finding> Findings)
{
    public const int SuspiciousFrom = 3, HighFrom = 6;

    public ThreatLevel Level => Score >= HighFrom ? ThreatLevel.High : Score >= SuspiciousFrom ? ThreatLevel.Suspicious : ThreatLevel.None;

    /// <summary>Only the reasons that raise suspicion, strongest first.</summary>
    public IEnumerable<Finding> Reasons => Findings.Where(f => f.Weight > 0).OrderByDescending(f => f.Weight);
}

/// <summary>
/// Decides whether a program that opened a port looks wrong. Every sign adds points with a reason in plain words;
/// a valid signature or a start from your own terminal takes points away. Nothing here is a verdict of "virus":
/// it is a list of things a careful person would want to look at. Only strong signs reach "suspicious", so an
/// ordinary dev server or a game launcher stays quiet.
/// </summary>
public static class ProcessCheck
{
    // Programs that have no business opening ports.
    private static readonly Dictionary<string, string> OfflineApps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["notepad.exe"] = "Блокнот",
        ["calc.exe"] = "Калькулятор",
        ["CalculatorApp.exe"] = "Калькулятор",
        ["wordpad.exe"] = "WordPad",
        ["write.exe"] = "WordPad",
        ["mspaint.exe"] = "Paint",
        ["charmap.exe"] = "Таблица символов",
        ["osk.exe"] = "Экранная клавиатура",
        ["magnify.exe"] = "Лупа",
        ["SnippingTool.exe"] = "Ножницы",
    };

    // Core Windows programs that malware likes to borrow names from.
    private static readonly string[] WindowsNames =
    [
        "svchost", "csrss", "lsass", "winlogon", "services", "smss", "explorer", "wininit", "spoolsv",
        "taskhostw", "rundll32", "dllhost", "runtimebroker", "conhost", "ctfmon", "sihost", "dwm",
    ];

    // Windows tools that are often abused to run malware ("living off the land"). None of them should be a server.
    private static readonly HashSet<string> AbusedTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "mshta.exe", "certutil.exe", "bitsadmin.exe", "regsvr32.exe", "rundll32.exe", "wscript.exe", "cscript.exe",
        "msbuild.exe", "installutil.exe", "regasm.exe", "regsvcs.exe",
    };

    private static readonly HashSet<string> ScriptHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "powershell.exe", "pwsh.exe", "cmd.exe", "mshta.exe", "wscript.exe", "cscript.exe", "rundll32.exe",
        "regsvr32.exe", "python.exe", "pythonw.exe", "node.exe",
    };

    // Programs that should not start scripts or shells; when they do, it is often a malicious document.
    private static readonly HashSet<string> DocumentApps = new(StringComparer.OrdinalIgnoreCase)
    {
        "winword.exe", "excel.exe", "powerpnt.exe", "outlook.exe", "notepad.exe", "acrord32.exe", "acrobat.exe", "wordpad.exe",
    };

    // Stratum ports used by crypto-mining pools.
    private static readonly HashSet<int> MiningPorts = [3333, 4444, 5555, 6666, 7777, 9999, 14433, 14444, 3357, 5730, 10128, 20535, 45560, 45700];
    private static readonly HashSet<int> TorPorts = [9001, 9030, 9050, 9051, 9150];
    private static readonly HashSet<int> IrcPorts = [6667, 6697];

    // Ports that remote-control tools wait on by default.
    private static readonly HashSet<int> BackdoorPorts = [1337, 4444, 5554, 12345, 31337, 54321];

    public static Verdict Evaluate(ProcessFacts f, FolderHints? folders = null)
    {
        folders ??= FolderHints.Current;
        var findings = new List<Finding>();
        string name = System.IO.Path.GetFileName(f.FileName);
        string stem = System.IO.Path.GetFileNameWithoutExtension(name).ToLowerInvariant();

        // Who it is
        if (OfflineApps.TryGetValue(name, out var offline))
            findings.Add(new(5, $"«{offline}» не работает с сетью, а тут открыл порт"));

        if (f.Path is not null && !f.InWindowsFolder)
        {
            if (WindowsNames.Contains(stem))
                findings.Add(new(5, $"Называется как файл Windows ({name}), но лежит не в папке Windows"));
            else if (stem.Length >= 5 && WindowsNames.FirstOrDefault(w => w.Length >= 5 && OneEditApart(stem, w)) is { } lookalike)
                findings.Add(new(3, $"Имя похоже на файл Windows «{lookalike}.exe»"));

            if (folders.Place(f.Path) is { } place)
                findings.Add(new(place.Weight, $"Запущен из папки «{place.Name}»"));
        }

        switch (f.Signature?.State)
        {
            case SignatureState.Signed:
                findings.Add(new(-2, f.Signature.Publisher is { } p ? $"Подписан: {p}" : "Есть цифровая подпись"));
                break;
            case SignatureState.Unsigned when !f.InWindowsFolder:
                findings.Add(new(1, "Нет цифровой подписи"));
                break;
            case SignatureState.Broken:
                findings.Add(new(4, "Подпись не сходится: файл изменили после подписания"));
                break;
        }

        if (f.StartedByYou) findings.Add(new(-1, "Запущен из терминала, редактора или агентом"));

        if (AbusedTools.Contains(name))
            findings.Add(new(5, $"Системная утилита {name} открыла порт: так часто действуют вирусы"));

        if (f.ParentName is { } parent && DocumentApps.Contains(parent) && ScriptHosts.Contains(name))
            findings.Add(new(3, $"Запущен из {parent}: так часто действуют вредоносные документы"));

        // What it does
        if (f.ListenPorts.FirstOrDefault(BackdoorPorts.Contains) is > 0 and var backdoor)
            findings.Add(new(2, $"Порт {backdoor}: его по умолчанию открывают программы удалённого управления"));

        if (f.OpenToNetwork && f.Signature?.State != SignatureState.Signed && !f.StartedByYou)
            findings.Add(new(1, "Принимает подключения из сети, а не только с этого ПК"));

        if (f.Connections.FirstOrDefault(c => MiningPorts.Contains(c.RemotePort)) is { } mining)
            findings.Add(new(3, $"Соединение с портом {mining.RemotePort}: через такие порты работают майнинг-пулы"));
        if (f.Connections.FirstOrDefault(c => TorPorts.Contains(c.RemotePort)) is { } tor)
            findings.Add(new(2, $"Соединение с портом {tor.RemotePort}, это сеть Tor"));
        if (f.Connections.FirstOrDefault(c => IrcPorts.Contains(c.RemotePort)) is { } irc)
            findings.Add(new(2, $"Соединение с портом {irc.RemotePort}, это IRC: через него часто управляют заражёнными компьютерами"));

        return new Verdict(findings.Sum(x => x.Weight), findings);
    }

    /// <summary>True when one letter is changed, added, removed or two neighbours are swapped ("svch0st" vs "svchost").</summary>
    public static bool OneEditApart(string a, string b)
    {
        if (a == b || Math.Abs(a.Length - b.Length) > 1) return false;
        if (a.Length == b.Length)
        {
            var diffs = Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).ToList();
            return diffs.Count == 1 || (diffs.Count == 2 && diffs[1] == diffs[0] + 1 && a[diffs[0]] == b[diffs[1]] && a[diffs[1]] == b[diffs[0]]);
        }

        string longer = a.Length > b.Length ? a : b, shorter = a.Length > b.Length ? b : a;
        for (int i = 0; i < longer.Length; i++)
            if (longer.Remove(i, 1) == shorter) return true;
        return false;
    }
}

/// <summary>Folders where programs rarely live legitimately. Built from this PC's real folders, nothing hard-coded.</summary>
public sealed class FolderHints
{
    private readonly List<(string Prefix, string Name, int Weight)> _places;

    public FolderHints(IEnumerable<(string Prefix, string Name, int Weight)> places) =>
        _places = places.Where(p => !string.IsNullOrEmpty(p.Prefix))
            .Select(p => (p.Prefix.TrimEnd('\\') + "\\", p.Name, p.Weight))
            .OrderByDescending(p => p.Item1.Length) // most specific first: Temp inside AppData wins
            .ToList();

    public static FolderHints Current { get; } = new(
    [
        (System.IO.Path.GetTempPath(), "Temp", 2),
        (System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), "Temp", 2),
        (System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), "Загрузки", 2),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments) is { Length: > 0 } docs ? System.IO.Path.GetDirectoryName(docs)! : "", "Общие", 2),
        (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppData\\Roaming", 1),
    ]);

    public (string Name, int Weight)? Place(string path)
    {
        if (path.Contains("\\$Recycle.Bin\\", StringComparison.OrdinalIgnoreCase)) return ("Корзина", 3);
        foreach (var (prefix, name, weight) in _places)
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return (name, weight);
        return null;
    }
}
