using System.IO.Pipes;
using System.Text;
using Wipriss.Modules.Agents;

// Wipriss.AgentHook.exe claude          (Claude Code hook: the event comes on stdin)
// Wipriss.AgentHook.exe statusline      (Claude Code status line: its state comes on stdin, the line goes to stdout)
// Wipriss.AgentHook.exe codex "<json>"  (Codex notify: the event is the last argument)
try
{
    HookMessage? message = null;
    int wait = 400;
    if (args.Length >= 1 && args[0] is "claude" or "statusline")
    {
        // Claude Code's events are small; read a bounded amount so a broken pipe never keeps us alive.
        using var stdin = Console.OpenStandardInput();
        var buffer = new byte[256 * 1024];
        int total = 0, read;
        while (total < buffer.Length && (read = stdin.Read(buffer, total, buffer.Length - total)) > 0) total += read;
        string json = Encoding.UTF8.GetString(buffer, 0, total);

        if (args[0] == "claude")
            message = HookProtocol.FromClaude(json);
        else
        {
            // The line under Claude Code's prompt comes first: the island may be closed.
            var limits = HookProtocol.LimitsFromStatusLine(json);
            using (var stdout = Console.OpenStandardOutput())
            {
                var line = Encoding.UTF8.GetBytes(HookProtocol.StatusText(limits));
                stdout.Write(line, 0, line.Length);
            }
            if (limits is not null) message = new HookMessage("claude", HookKind.Limits, "", "", "", limits);
            wait = 120; // the status line runs often: never hold Claude Code up when Wipriss is not running
        }
    }
    else if (args.Length >= 2 && args[0] == "codex")
    {
        message = HookProtocol.FromCodex(args[^1]);
    }

    if (message is null || message.Kind == HookKind.Other) return 0;

    using var pipe = new NamedPipeClientStream(".", HookProtocol.PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
    pipe.Connect(wait); // Wipriss is not running: give up quickly
    var bytes = Encoding.UTF8.GetBytes(HookProtocol.Write(message));
    if (bytes.Length <= HookProtocol.MaxMessageBytes)
    {
        pipe.Write(bytes, 0, bytes.Length);
        pipe.Flush();
    }
}
catch (Exception)
{
    // Never disturb the agent: whatever went wrong, it simply goes on.
}
return 0;
