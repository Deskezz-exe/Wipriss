using System.IO;
using System.Net;
using Wipriss.ProcessTools;

namespace Wipriss.Tests;

public class ProcessCheckTests
{
    private static readonly FolderHints Folders = new(
    [
        (@"D:\Profile\AppData\Local\Temp", "Temp", 2),
        (@"D:\Profile\Downloads", "Загрузки", 2),
        (@"D:\Profile\AppData\Roaming", "AppData\\Roaming", 1),
    ]);

    private static readonly FileSignature Signed = new(SignatureState.Signed, "Some Vendor");
    private static readonly FileSignature Unsigned = new(SignatureState.Unsigned, null);

    private static Verdict Check(ProcessFacts facts) => ProcessCheck.Evaluate(facts, Folders);

    private static ConnectionEntry To(int port) => new(IPAddress.Parse("203.0.113.10"), port, 1234);

    [Fact]
    public void Notepad_with_a_port_is_suspicious_even_though_windows_signed_it()
    {
        var verdict = Check(new ProcessFacts
        {
            Path = @"C:\Windows\System32\notepad.exe", FileName = "notepad.exe", InWindowsFolder = true,
            Signature = new FileSignature(SignatureState.Signed, "Microsoft Windows"), ListenPorts = [8080],
        });

        Assert.NotEqual(ThreatLevel.None, verdict.Level);
        Assert.Contains(verdict.Reasons, r => r.Text.Contains("Блокнот"));
    }

    [Fact]
    public void Dev_server_started_by_you_is_fine()
    {
        var verdict = Check(new ProcessFacts
        {
            Path = @"C:\Program Files\nodejs\node.exe", FileName = "node.exe", Signature = Signed, StartedByYou = true,
            ListenPorts = [5173], OpenToNetwork = true,
        });

        Assert.Equal(ThreatLevel.None, verdict.Level);
    }

    [Fact]
    public void Your_own_unsigned_build_from_a_terminal_is_fine() =>
        Assert.Equal(ThreatLevel.None, Check(new ProcessFacts
        {
            Path = @"D:\Projects\shop\bin\server.exe", FileName = "server.exe", Signature = Unsigned, StartedByYou = true,
            ListenPorts = [8080], OpenToNetwork = true,
        }).Level);

    [Fact]
    public void Signed_app_from_explorer_is_fine() =>
        Assert.Equal(ThreatLevel.None, Check(new ProcessFacts
        {
            Path = @"D:\Profile\AppData\Local\Discord\app-1.0\Discord.exe", FileName = "Discord.exe", Signature = Signed, ListenPorts = [6463],
        }).Level);

    [Fact]
    public void Fake_svchost_in_temp_is_dangerous()
    {
        var verdict = Check(new ProcessFacts
        {
            Path = @"D:\Profile\AppData\Local\Temp\svchost.exe", FileName = "svchost.exe", Signature = Unsigned, ListenPorts = [4444], OpenToNetwork = true,
        });

        Assert.Equal(ThreatLevel.High, verdict.Level);
        Assert.Contains(verdict.Reasons, r => r.Text.Contains("файл Windows"));
    }

    [Fact]
    public void Unsigned_program_from_downloads_open_to_the_network_is_suspicious() =>
        Assert.Equal(ThreatLevel.Suspicious, Check(new ProcessFacts
        {
            Path = @"D:\Profile\Downloads\tool.exe", FileName = "tool.exe", Signature = Unsigned, ListenPorts = [9000], OpenToNetwork = true,
        }).Level);

    [Fact]
    public void Miner_talking_to_a_pool_is_flagged()
    {
        var verdict = Check(new ProcessFacts
        {
            Path = @"D:\Profile\AppData\Roaming\upd\worker.exe", FileName = "worker.exe", Signature = Unsigned,
            ListenPorts = [9100], Connections = [To(3333)],
        });

        Assert.NotEqual(ThreatLevel.None, verdict.Level);
        Assert.Contains(verdict.Reasons, r => r.Text.Contains("майнинг"));
    }

    [Fact]
    public void System_tool_holding_a_port_is_suspicious() =>
        Assert.NotEqual(ThreatLevel.None, Check(new ProcessFacts
        {
            Path = @"C:\Windows\System32\mshta.exe", FileName = "mshta.exe", InWindowsFolder = true,
            Signature = new FileSignature(SignatureState.Signed, "Microsoft Windows"), ListenPorts = [8081],
        }).Level);

    [Fact]
    public void Broken_signature_counts_heavily() =>
        Assert.NotEqual(ThreatLevel.None, Check(new ProcessFacts
        {
            Path = @"D:\Apps\x\app.exe", FileName = "app.exe", Signature = new FileSignature(SignatureState.Broken, null), ListenPorts = [8000],
        }).Level);

    [Theory]
    [InlineData("svch0st", "svchost", true)]
    [InlineData("scvhost", "svchost", true)]
    [InlineData("svchosts", "svchost", true)]
    [InlineData("svchost", "svchost", false)]
    [InlineData("chrome", "svchost", false)]
    public void One_edit_apart(string a, string b, bool expected) => Assert.Equal(expected, ProcessCheck.OneEditApart(a, b));
}

public class PortOwnerTests
{
    private static readonly ProjectFolders Folders = new(
        [@"D:\Profile", @"D:\Profile\Desktop", @"D:\Profile\Documents", @"D:\Profile\Downloads"],
        [@"C:\Windows", @"C:\Program Files", @"D:\Profile\AppData\Roaming", @"D:\Profile\AppData\Local"]);

    private static ProcessEntry P(int pid, int parent, string name, long created) => new(pid, parent, name, 1, created, 0, 0);

    [Fact]
    public void Server_started_by_claude_code_through_bash_is_claudes()
    {
        var claude = P(10, 1, "claude.exe", 100);
        var bash = P(11, 10, "bash.exe", 110);
        var node = P(12, 11, "node.exe", 120);
        Assert.Equal(Starter.ClaudeCode, PortOwner.Who([claude, bash, node], node, _ => null));
    }

    [Fact]
    public void Claude_code_running_under_node_is_known_by_its_command()
    {
        var agent = P(10, 1, "node.exe", 100);
        var server = P(12, 10, "python.exe", 120);
        string? Cmd(ProcessEntry p) => p.Pid == 10 ? @"node C:\npm\node_modules\@anthropic-ai\claude-code\cli.js" : null;
        Assert.Equal(Starter.ClaudeCode, PortOwner.Who([agent, server], server, Cmd));
    }

    [Fact]
    public void Server_from_a_terminal_is_yours_and_an_app_from_explorer_is_neither()
    {
        var explorer = P(5, 1, "explorer.exe", 50);
        var terminal = P(6, 5, "WindowsTerminal.exe", 60);
        var shell = P(7, 6, "pwsh.exe", 70);
        var node = P(8, 7, "node.exe", 80);
        var discord = P(9, 5, "Discord.exe", 90);
        var all = new[] { explorer, terminal, shell, node, discord };
        Assert.Equal(Starter.Terminal, PortOwner.Who(all, node, _ => null));
        Assert.Equal(Starter.Other, PortOwner.Who(all, discord, _ => null));
    }

    [Fact]
    public void A_reused_parent_pid_is_not_followed()
    {
        // PID 10 now belongs to a claude.exe started after the server: it is not the server's parent.
        var claude = P(10, 1, "claude.exe", 500);
        var node = P(12, 10, "node.exe", 120);
        Assert.Equal(Starter.Other, PortOwner.Who([claude, node], node, _ => null));
    }

    [Theory]
    [InlineData("node.exe", @"node D:\Profile\.n8n\node_modules\n8n\bin\n8n", null, "n8n")]
    [InlineData("node.exe", @"node D:\Projects\shop\node_modules\vite\bin\vite.js --port 1717", null, "vite")]
    [InlineData("python.exe", "python -m uvicorn main:app", null, "uvicorn")]
    [InlineData("Discord.exe", null, "Discord", "Discord")]
    [InlineData("tool.exe", null, null, "tool")]
    public void App_names_read_naturally(string image, string? command, string? product, string expected) =>
        Assert.Equal(expected, PortOwner.AppName(image, command, product));

    [Theory]
    [InlineData(@"D:\Profile\Downloads\Projects\Интернет Магазин Proekt", null, "Интернет Магазин Proekt")]
    [InlineData(@"D:\Profile", @"node D:\Work\shop\node_modules\vite\bin\vite.js", "shop")]
    [InlineData(@"D:\Profile", null, null)]
    [InlineData(@"C:\Program Files\App", null, null)]
    [InlineData(@"D:\Profile\AppData\Local\Discord", null, null)]
    [InlineData(@"D:\", null, null)]
    public void Project_is_the_working_folder_when_it_is_a_project(string folder, string? command, string? expected) =>
        Assert.Equal(expected, PortOwner.ProjectName(folder, command, Folders));

    [Fact]
    public void Agent_mark_in_the_environment_is_found_by_name()
    {
        Environment.SetEnvironmentVariable("WIPRISS_TEST_MARK", "1");
        try
        {
            Assert.Equal("WIPRISS_TEST_MARK", ProcessQuery.EnvironmentName(Environment.ProcessId, ["WIPRISS_NO_SUCH_MARK", "WIPRISS_TEST_MARK"]));
            Assert.Null(ProcessQuery.EnvironmentName(Environment.ProcessId, ["WIPRISS_NO_SUCH_MARK"]));
        }
        finally { Environment.SetEnvironmentVariable("WIPRISS_TEST_MARK", null); }
        Assert.Equal(Starter.ClaudeCode, PortOwner.AgentOfMarker("CLAUDECODE"));
        Assert.Null(PortOwner.AgentOfMarker(null));
    }

    [Fact]
    public void Working_folder_of_this_process_is_read()
    {
        string? folder = ProcessQuery.CurrentDirectory(Environment.ProcessId);
        Assert.Equal(Environment.CurrentDirectory.TrimEnd('\\'), folder, ignoreCase: true);
    }
}

public class FileTrustTests
{
    private static string DotnetExe => Path.Combine(
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", "..")), "dotnet.exe");

    [Fact]
    public void Signed_program_has_its_publisher()
    {
        var signature = FileTrust.Check(DotnetExe);
        Assert.Equal(SignatureState.Signed, signature.State);
        Assert.Equal("Microsoft Corporation", signature.Publisher);
    }

    [Fact]
    public void Windows_catalog_signed_file_counts_as_signed() =>
        Assert.Equal(SignatureState.Signed, FileTrust.Check(Path.Combine(Environment.SystemDirectory, "notepad.exe")).State);

    [Fact]
    public void Unsigned_and_tampered_files_are_told_apart()
    {
        string dir = Path.Combine(Path.GetTempPath(), "wipriss-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string unsigned = Path.Combine(dir, "plain.exe");
            File.WriteAllBytes(unsigned, new byte[4096]);
            Assert.Equal(SignatureState.Unsigned, FileTrust.Check(unsigned).State);

            string tampered = Path.Combine(dir, "tampered.exe");
            File.Copy(DotnetExe, tampered);
            byte[] bytes = File.ReadAllBytes(tampered);
            bytes[bytes.Length / 3] ^= 0xFF; // inside the signed code, not the signature
            File.WriteAllBytes(tampered, bytes);
            Assert.Equal(SignatureState.Broken, FileTrust.Check(tampered).State);

            Assert.Equal(SignatureState.Unknown, FileTrust.Check(Path.Combine(dir, "missing.exe")).State);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}

public class PortTableConnectionTests
{
    [Fact]
    public void Internet_connections_leave_out_this_pc()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using var client = new System.Net.Sockets.TcpClient();
            client.Connect(IPAddress.Loopback, port);
            Assert.DoesNotContain(PortTable.InternetConnections(), c => c.RemotePort == port && c.Pid == Environment.ProcessId);
        }
        finally
        {
            listener.Stop();
        }
    }
}
