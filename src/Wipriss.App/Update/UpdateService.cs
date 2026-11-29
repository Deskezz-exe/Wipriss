using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using Wipriss.App.Shell;
using Wipriss.Core.Settings;
using Wipriss.Updater;

namespace Wipriss.App.Update;

internal enum UpdateStage { Idle, Checking, Downloading, Ready, Installing }

/// <summary>A newer version, as Wipriss.Updater.exe reported it.</summary>
internal sealed record NewVersion(string Version, long Size, string[] Notes);

/// <summary>
/// Looks for a new version after a start and once a day, and installs it when the user says yes. The network work is
/// done by Wipriss.Updater.exe, which runs only for that moment. Lives on the UI thread.
/// </summary>
internal sealed class UpdateService : IDisposable
{
    private const string UpdaterFile = "Wipriss.Updater.exe";

    // Windows of these keep unsaved work or a running job: they are never closed for an update.
    private static readonly string[] BusyPrograms = ["Wipriss.Reader", "Wipriss.Cleaner", "Wipriss.Converter"];

    private readonly SettingsStore _store;
    private readonly Dispatcher _dispatcher;
    private Timer? _timer;
    private Process? _updater;
    private bool _disposed;

    public UpdateService(SettingsStore store, Dispatcher dispatcher)
    {
        _store = store;
        _dispatcher = dispatcher;
    }

    /// <summary>Put there by the installer. A build folder of a developer is never updated over.</summary>
    public static bool IsInstalled { get; } =
        File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe")) && File.Exists(UpdaterPath);

    public static string CurrentVersion { get; } = typeof(App).Assembly.GetName().Version is { } v ? v.ToString(3) : "";

    private static string UpdaterPath => Path.Combine(AppContext.BaseDirectory, UpdaterFile);

    public UpdateStage Stage { get; private set; }

    public int Percent { get; private set; }

    /// <summary>The newer version, once found.</summary>
    public NewVersion? Found { get; private set; }

    /// <summary>What went wrong last time, in the user's words.</summary>
    public string? Problem { get; private set; }

    /// <summary>Stage, percent or the found version changed.</summary>
    public event Action? Changed;

    /// <summary>A scheduled check found a version the user should hear about.</summary>
    public event Action? Offered;

    public void Start()
    {
        if (!IsInstalled || !_store.Current.CheckForUpdates) return;
        Schedule(UpdateSchedule.AtStart(_store.Current.LastUpdateCheck, DateTimeOffset.Now));
    }

    public void SetAutomatic(bool on)
    {
        _store.Update(s => s.CheckForUpdates = on);
        _timer?.Dispose();
        _timer = null;
        Start();
    }

    /// <summary>The user said "later": no reminders for a few days (settings still show the version).</summary>
    public void Postpone() => _store.Update(s => s.RemindUpdateAfter = DateTimeOffset.Now + UpdateSchedule.Later);

    private void Schedule(TimeSpan wait)
    {
        _timer?.Dispose();
        _timer = new Timer(_ => _dispatcher.BeginInvoke(() => { _ = ScheduledCheckAsync(); }), null, wait, Timeout.InfiniteTimeSpan);
    }

    private async Task ScheduledCheckAsync()
    {
        if (_disposed || !_store.Current.CheckForUpdates) return;
        bool answered = await CheckAsync();
        if (_disposed || !_store.Current.CheckForUpdates) return;
        Schedule(UpdateSchedule.AfterCheck(answered));
        if (answered && Found is not null && Stage == UpdateStage.Idle
            && !(_store.Current.RemindUpdateAfter is { } after && DateTimeOffset.Now < after))
            Offered?.Invoke();
    }

    /// <summary>Asks now. Returns false when there was no answer.</summary>
    public async Task<bool> CheckAsync()
    {
        if (Stage != UpdateStage.Idle || !IsInstalled) return false;
        Set(UpdateStage.Checking);
        UpdateReply? answer = null;
        try { await RunAsync("check", reply => answer = reply); }
        finally { if (!_disposed) Stage = UpdateStage.Idle; }
        if (_disposed) return false;

        switch (answer?.Kind)
        {
            case UpdateReplyKind.Latest:
                Found = null;
                break;
            case UpdateReplyKind.Available when answer.Version is not null:
                Found = new NewVersion(answer.Version, answer.Size, answer.Notes ?? []);
                break;
            default:
                Problem = Explain(answer?.Error ?? UpdateError.NotStarted);
                Changed?.Invoke();
                return false;
        }
        _store.Update(s => s.LastUpdateCheck = DateTimeOffset.Now);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Downloads the found version, checks it, and starts its installer, which closes and restarts Wipriss.</summary>
    public async Task InstallAsync()
    {
        if (Stage != UpdateStage.Idle || !IsInstalled || Found is not { } found) return;
        Percent = 0;
        Set(UpdateStage.Downloading);
        UpdateReply? last = null;
        try
        {
            await RunAsync($"install {found.Version}", reply =>
            {
                last = reply;
                switch (reply.Kind)
                {
                    case UpdateReplyKind.Progress:
                        Percent = reply.Percent;
                        Changed?.Invoke();
                        break;
                    case UpdateReplyKind.Ready:
                        Set(UpdateStage.Ready);
                        Continue();
                        break;
                }
            });
        }
        finally { if (!_disposed && last?.Kind != UpdateReplyKind.Started) Stage = UpdateStage.Idle; }
        if (_disposed) return;

        // Started: the installer asks Wipriss to exit in a moment.
        if (last?.Kind != UpdateReplyKind.Started && !_cancelled) Problem = Explain(last?.Kind == UpdateReplyKind.Error ? last.Error : UpdateError.NotStarted);
        _cancelled = false;
        Changed?.Invoke();
    }

    private bool _cancelled;

    /// <summary>The download is checked and waits: goes on if no table or cleaner window is open.</summary>
    public void Continue()
    {
        if (Stage != UpdateStage.Ready || _updater is not { } updater) return;
        if (IsBusy())
        {
            Problem = "Сначала закройте окна таблиц и очистителя Wipriss: обновление их не закрывает.";
            Changed?.Invoke();
            return;
        }
        Set(UpdateStage.Installing);
        try
        {
            updater.StandardInput.WriteLine("go");
            updater.StandardInput.Flush();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
    }

    public void Cancel()
    {
        if (Stage is not (UpdateStage.Downloading or UpdateStage.Ready)) return;
        _cancelled = true;
        CloseInput();
    }

    private static bool IsBusy()
    {
        foreach (var name in BusyPrograms)
        {
            var running = Process.GetProcessesByName(name);
            foreach (var p in running) p.Dispose();
            if (running.Length > 0) return true;
        }
        return false;
    }

    private void Set(UpdateStage stage)
    {
        Stage = stage;
        Problem = null;
        Changed?.Invoke();
    }

    /// <summary>Runs the updater to its end; replies arrive on the UI thread.</summary>
    private async Task RunAsync(string arguments, Action<UpdateReply> onReply)
    {
        var start = new ProcessStartInfo(UpdaterPath, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = new UTF8Encoding(false),
        };
        try
        {
            using var process = Process.Start(start);
            if (process is null) return;
            _updater = process;
            try
            {
                while (await process.StandardOutput.ReadLineAsync() is { } line)
                {
                    UpdateReply? reply = null;
                    try { reply = JsonSerializer.Deserialize(line, UpdateJson.Default.UpdateReply); }
                    catch (JsonException) { }
                    if (reply is not null && !_disposed) onReply(reply);
                }
                await process.WaitForExitAsync();
            }
            finally { _updater = null; }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            CrashLog.Write(ex);
        }
    }

    private void CloseInput()
    {
        try { _updater?.StandardInput.Close(); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
    }

    private static string Explain(UpdateError error) => error switch
    {
        UpdateError.Network => "Нет связи с GitHub. Проверьте интернет и попробуйте ещё раз.",
        UpdateError.Limited => "GitHub просит подождать. Попробуйте через час.",
        UpdateError.Damaged => "Файл скачался с ошибкой и удалён: контрольная сумма не совпала.",
        UpdateError.Disk => "Не получилось записать файл. Проверьте, есть ли место на диске.",
        UpdateError.NotStarted => "Windows не дала запустить установщик.",
        _ => "Что-то не так с новой версией на GitHub. Попробуйте позже.",
    };

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
        // Before "go" this throws the download away; after it the installer is already on its own.
        CloseInput();
    }
}
