namespace Wipriss.ProcessTools;

/// <summary>Who started a program: an AI agent, you from a terminal or an editor, or nobody in particular.</summary>
public enum Starter
{
    /// <summary>Started on its own or from Explorer (a double-click, autostart).</summary>
    Other,

    /// <summary>A terminal or a code editor is among its parents: you typed the command.</summary>
    Terminal,

    ClaudeCode,
    Codex,
}

/// <summary>
/// Plain-words facts about the program behind a port: who started it, what to call it and which project it serves.
/// Pure functions over the process list, so they are easy to test.
/// </summary>
public static class PortOwner
{
    private const int MaxDepth = 24;

    private static readonly HashSet<string> Terminals = new(StringComparer.OrdinalIgnoreCase)
    {
        "WindowsTerminal.exe", "OpenConsole.exe", "wt.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "bash.exe",
        "mintty.exe", "wezterm-gui.exe", "alacritty.exe", "ConEmu64.exe", "ConEmuC64.exe", "Hyper.exe", "Tabby.exe",
        "Code.exe", "Code - Insiders.exe", "Cursor.exe", "Windsurf.exe", "Zed.exe", "devenv.exe", "idea64.exe",
        "rider64.exe", "pycharm64.exe", "webstorm64.exe", "goland64.exe", "clion64.exe", "phpstorm64.exe", "sublime_text.exe",
    };

    // Where the climb stops: past these nothing says more about who asked for the program.
    private static readonly HashSet<string> Roots = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe", "services.exe", "svchost.exe", "wininit.exe", "winlogon.exe", "userinit.exe", "sihost.exe",
    };

    /// <summary>Runtimes that run someone else's code: the script is the real program.</summary>
    public static readonly HashSet<string> Runtimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "node", "bun", "deno", "python", "pythonw", "py", "dotnet", "java", "javaw", "ruby", "php", "php-cgi",
    };

    /// <summary>
    /// Climbs the parents (each started before its child, so a reused PID is never followed) and reports the first
    /// agent; failing that, whether a terminal or an editor is up the line.
    /// </summary>
    public static Starter Who(IReadOnlyList<ProcessEntry> all, ProcessEntry process, Func<ProcessEntry, string?> commandLine)
    {
        bool terminal = false;
        var node = ProcessTree.ParentOf(all, process);
        for (int depth = 0; node is not null && depth < MaxDepth; depth++)
        {
            if (AgentOf(node.Name, commandLine(node)) is { } agent) return agent;
            if (Roots.Contains(node.Name)) break;
            if (Terminals.Contains(node.Name)) terminal = true;
            node = ProcessTree.ParentOf(all, node);
        }
        return terminal ? Starter.Terminal : Starter.Other;
    }

    /// <summary>Claude Code (its own claude.exe or the npm package under node) or Codex; null for anything else.</summary>
    public static Starter? AgentOf(string imageName, string? commandLine)
    {
        string exe = Path.GetFileNameWithoutExtension(imageName);
        if (exe.Equals("claude", StringComparison.OrdinalIgnoreCase)) return Starter.ClaudeCode;
        if (exe.Equals("codex", StringComparison.OrdinalIgnoreCase)) return Starter.Codex;
        if (commandLine is null || !Runtimes.Contains(exe)) return null;
        string cmd = commandLine.Replace('\\', '/');
        if (cmd.Contains("@anthropic-ai/claude-code", StringComparison.OrdinalIgnoreCase)) return Starter.ClaudeCode;
        if (cmd.Contains("@openai/codex", StringComparison.OrdinalIgnoreCase)) return Starter.Codex;
        return null;
    }

    /// <summary>Environment variables the agents set for the commands they run; children inherit them.</summary>
    public static IReadOnlyList<string> AgentMarkers { get; } = ["CLAUDECODE", "CODEX_SANDBOX", "CODEX_SANDBOX_NETWORK_DISABLED"];

    public static Starter? AgentOfMarker(string? marker) => marker switch
    {
        "CLAUDECODE" => Starter.ClaudeCode,
        "CODEX_SANDBOX" or "CODEX_SANDBOX_NETWORK_DISABLED" => Starter.Codex,
        _ => null,
    };

    public static string? StarterText(Starter starter) => starter switch
    {
        Starter.ClaudeCode => "Claude Code",
        Starter.Codex => "Codex",
        Starter.Terminal => "вы",
        _ => null,
    };

    /// <summary>
    /// What to call the program: for a runtime the script ("n8n", "vite", "uvicorn", "manage.py runserver"),
    /// otherwise the product name from the file ("Discord"), otherwise the file name.
    /// </summary>
    public static string AppName(string imageName, string? commandLine, string? productName)
    {
        string exe = Path.GetFileNameWithoutExtension(imageName);
        if (Runtimes.Contains(exe))
        {
            string text = CommandLineText.Short(commandLine, imageName);
            int space = text.IndexOf(' ');
            if (space > 0) return text[(space + 1)..];
            return exe;
        }
        return string.IsNullOrWhiteSpace(productName) || productName.Length > 40 ? exe : productName.Trim();
    }

    /// <summary>
    /// The project folder's name: the working folder when it is a real project (not the profile, Windows or an install
    /// folder), else the folder in front of "node_modules" in the command. Null when nothing points at a project.
    /// </summary>
    public static string? ProjectName(string? workingFolder, string? commandLine, ProjectFolders folders)
    {
        if (workingFolder is not null && folders.IsProject(workingFolder))
            return Path.GetFileName(workingFolder.TrimEnd('\\'));

        if (commandLine is null) return null;
        foreach (string arg in CommandLineText.Split(commandLine))
        {
            string path = arg.Replace('/', '\\');
            int at = path.IndexOf("\\node_modules\\", StringComparison.OrdinalIgnoreCase);
            if (at > 0 && folders.IsProject(path[..at])) return Path.GetFileName(path[..at]);
        }
        return null;
    }
}

/// <summary>
/// Folders that are never "a project". Install places (Windows, Program Files, AppData, Temp) with everything inside
/// them; the profile, desktop, documents and downloads only themselves, since projects live in their subfolders.
/// </summary>
public sealed class ProjectFolders(IEnumerable<string> homes, IEnumerable<string> installs)
{
    private readonly string[] _homes = Clean(homes);
    private readonly string[] _installs = Clean(installs);

    public static ProjectFolders Current { get; } = new(
        [
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        ],
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Path.GetTempPath(),
        ]);

    public bool IsProject(string folder)
    {
        folder = folder.TrimEnd('\\');
        if (folder.Length <= 3) return false; // a drive root
        foreach (string place in _installs)
            if (folder.Equals(place, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(place + "\\", StringComparison.OrdinalIgnoreCase))
                return false;
        return !_homes.Any(h => folder.Equals(h, StringComparison.OrdinalIgnoreCase));
    }

    private static string[] Clean(IEnumerable<string> folders) =>
        [.. folders.Where(p => !string.IsNullOrEmpty(p)).Select(p => p.TrimEnd('\\'))];
}
