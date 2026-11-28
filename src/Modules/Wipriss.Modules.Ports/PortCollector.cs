using System.Diagnostics;
using System.IO;
using System.Net;
using Wipriss.ProcessTools;

namespace Wipriss.Modules.Ports;

/// <summary>A port one of your programs waits on, with everything the list shows about it.</summary>
/// <param name="Name">What to call the program: "n8n", "vite", "Discord".</param>
/// <param name="Project">The project folder it serves, if any ("Интернет-магазин").</param>
/// <param name="Launcher">The program that started it (npm, a watcher), when stopping only the server may get it restarted.</param>
internal sealed record OpenPort(
    int Port,
    IReadOnlyList<IPAddress> Addresses,
    int Pid,
    ProcessEntry? Process,
    ProcessKind Kind,
    string? Path,
    string Name,
    string? Project,
    Starter Starter,
    Verdict Verdict,
    ProcessEntry? Launcher,
    string? LauncherCommand)
{
    public bool OpenToNetwork => Addresses.Any(a => a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || !IPAddress.IsLoopback(a));

    public bool IsSuspicious => Verdict.Level != ThreatLevel.None;

    /// <summary>A server you or an agent started (or a container): the list puts these first.</summary>
    public bool IsDev => Starter != Starter.Other || Kind is ProcessKind.Docker or ProcessKind.Wsl
        || (Process is { } p && PortOwner.Runtimes.Contains(System.IO.Path.GetFileNameWithoutExtension(p.Name)));

    public string Key => $"{Port}:{Pid}";
}

/// <summary>
/// Reads the TCP ports that wait for connections and keeps only those of your own programs: Windows itself, services
/// and other users are left out, and a Microsoft program from the Windows folder is shown only when something about
/// it looks wrong. Details of each process (path, command, folder, signature, who started it) are read once and kept
/// while it runs, so a refresh only asks Windows about new ones. One collect at a time.
/// </summary>
internal sealed class PortCollector
{
    private sealed record Details(string? Path, string? CommandLine, string? Folder, string? Product, Starter Starter, string? ParentName);

    private readonly object _gate = new();
    private readonly Dictionary<(int Pid, long Created), Details> _details = [];
    private readonly Dictionary<string, FileSignature> _signatures = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";

    public IReadOnlyList<ProcessEntry> LastSnapshot { get; private set; } = [];

    public List<OpenPort> Collect()
    {
        lock (_gate)
        {
            var ports = PortTable.TcpListeners();
            var all = ProcessSnapshot.Take();
            var byPid = new Dictionary<int, ProcessEntry>();
            foreach (var p in all) byPid.TryAdd(p.Pid, p);
            var connections = PortTable.InternetConnections().ToLookup(c => c.Pid);

            var alive = new HashSet<(int, long)>();
            var items = new List<OpenPort>();
            foreach (var byProcess in ports.GroupBy(e => e.Pid))
            {
                int pid = byProcess.Key;
                byPid.TryGetValue(pid, out var process);
                var kind = process is not null
                    ? ProcessGuard.KindOf(process)
                    : ProcessGuard.KindOf("", pid, ProcessQuery.SessionOf(pid));
                if (kind is ProcessKind.Windows or ProcessKind.Service or ProcessKind.Self || process is null) continue;

                var d = DetailsOf(all, process, alive);
                var listen = byProcess.Select(e => e.Port).Distinct().ToList();
                Verdict verdict = new(0, []);
                if (kind == ProcessKind.App)
                {
                    bool inWindows = d.Path?.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase) ?? false;
                    verdict = ProcessCheck.Evaluate(new ProcessFacts
                    {
                        Path = d.Path,
                        FileName = process.Name,
                        InWindowsFolder = inWindows,
                        Signature = d.Path is null ? null : SignatureOf(d.Path),
                        ParentName = d.ParentName,
                        StartedByYou = d.Starter != Starter.Other,
                        ListenPorts = listen,
                        OpenToNetwork = byProcess.Any(e => !e.IsLoopback),
                        Connections = [.. connections[pid]],
                    });
                    // Windows' own programs (from its folder, signed, nothing odd) are not what you came for.
                    if (inWindows && verdict.Score <= 0) continue;
                }

                string name = kind switch
                {
                    ProcessKind.Docker => "Docker",
                    ProcessKind.Wsl => "WSL",
                    _ => PortOwner.AppName(process.Name, d.CommandLine, d.Product),
                };
                string? project = kind == ProcessKind.App ? PortOwner.ProjectName(d.Folder, d.CommandLine, ProjectFolders.Current) : null;

                ProcessEntry? launcher = null;
                string? launcherCommand = null;
                if (kind == ProcessKind.App && ProcessTree.ParentOf(all, process) is { } parent && ProcessGuard.KindOf(parent) == ProcessKind.App)
                {
                    var pd = DetailsOf(all, parent, alive);
                    // Never offer to stop the agent itself, even when it runs under node.
                    if (PortOwner.AgentOf(parent.Name, pd.CommandLine) is null && Launchers.IsLauncher(parent.Name, pd.CommandLine))
                    {
                        launcher = parent;
                        launcherCommand = LauncherText(parent, pd.CommandLine);
                    }
                }

                foreach (var group in byProcess.GroupBy(e => e.Port))
                    items.Add(new OpenPort(group.Key, group.Select(e => e.Address).Distinct().ToList(), pid, process, kind, d.Path,
                        name, project, d.Starter, verdict, launcher, launcherCommand));
            }

            foreach (var gone in _details.Keys.Where(k => !alive.Contains(k)).ToList())
                _details.Remove(gone);

            LastSnapshot = all;
            return Ordered(items);
        }
    }

    /// <summary>What looks wrong first, then your servers and containers, then other programs; by port inside each.</summary>
    public static List<OpenPort> Ordered(IEnumerable<OpenPort> items) =>
        [.. items.OrderBy(i => i.IsSuspicious ? 0 : i.IsDev ? 1 : 2).ThenBy(i => i.Port).ThenBy(i => i.Pid)];

    private Details DetailsOf(IReadOnlyList<ProcessEntry> all, ProcessEntry process, HashSet<(int, long)> alive)
    {
        var key = (process.Pid, process.CreateTime);
        alive.Add(key);
        if (_details.TryGetValue(key, out var details)) return details;

        string? path = ProcessQuery.ImagePath(process.Pid);
        string? product = null;
        if (path is not null)
            try
            {
                var info = FileVersionInfo.GetVersionInfo(path);
                product = string.IsNullOrWhiteSpace(info.FileDescription) ? info.ProductName : info.FileDescription;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }

        var parent = ProcessTree.ParentOf(all, process);
        var starter = PortOwner.Who(all, process, p => CommandLineOf(p, alive));
        // The shell between an agent and its server is often gone; the agent's mark in the environment stays.
        if (starter is not (Starter.ClaudeCode or Starter.Codex)
            && PortOwner.AgentOfMarker(ProcessQuery.EnvironmentName(process.Pid, PortOwner.AgentMarkers)) is { } agent)
            starter = agent;
        details = new Details(path, ProcessQuery.CommandLine(process.Pid), ProcessQuery.CurrentDirectory(process.Pid), product,
            starter, parent?.Name);
        _details[key] = details;
        return details;
    }

    // Parents are asked for their command line only (an agent under node is known by it); kept like the rest.
    private readonly Dictionary<(int, long), string?> _parentCommands = [];

    private string? CommandLineOf(ProcessEntry p, HashSet<(int, long)> alive)
    {
        var key = (p.Pid, p.CreateTime);
        if (_details.TryGetValue(key, out var d)) return d.CommandLine;
        if (!_parentCommands.TryGetValue(key, out var command))
        {
            // Only runtimes can hide an agent; for anything else the name says enough.
            command = PortOwner.Runtimes.Contains(System.IO.Path.GetFileNameWithoutExtension(p.Name)) ? ProcessQuery.CommandLine(p.Pid) : null;
            if (_parentCommands.Count > 512) _parentCommands.Clear();
            _parentCommands[key] = command;
        }
        return command;
    }

    /// <summary>Checked once per file: WinVerifyTrust takes a few milliseconds.</summary>
    private FileSignature SignatureOf(string path)
    {
        if (_signatures.TryGetValue(path, out var signature)) return signature;
        signature = FileTrust.Check(path);
        if (_signatures.Count > 256) _signatures.Clear();
        _signatures[path] = signature;
        return signature;
    }

    /// <summary>"npm run dev" rather than "cmd /c npm run dev".</summary>
    private static string LauncherText(ProcessEntry launcher, string? commandLine)
    {
        if (commandLine is null) return System.IO.Path.GetFileNameWithoutExtension(launcher.Name);
        if (!launcher.Name.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase)) return CommandLineText.Short(commandLine, launcher.Name);

        var words = CommandLineText.Split(commandLine).Skip(1)
            .SkipWhile(w => w.StartsWith('/'))
            .Select(w => w.Contains('\\') ? System.IO.Path.GetFileNameWithoutExtension(w) : w)
            .Take(4);
        string text = string.Join(' ', words);
        return text.Length == 0 ? "cmd" : text;
    }
}
