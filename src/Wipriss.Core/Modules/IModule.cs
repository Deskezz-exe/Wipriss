using System.Windows;
using System.Windows.Threading;

namespace Wipriss.Core.Modules;

/// <summary>
/// A pluggable feature of the island. While idle a module may only react to Windows events
/// (never poll), and it builds its UI only when its panel opens.
/// </summary>
public interface IModule
{
    ModuleInfo Info { get; }

    /// <summary>Short status under the tile, e.g. "3 заметки". Read when the island opens.</summary>
    string Summary { get; }

    /// <summary>Panel size in device-independent pixels.</summary>
    Size PanelSize { get; }

    /// <summary>Called when the module is switched on. Subscribe to events here, never poll.</summary>
    void Start(IModuleHost host);

    /// <summary>Called when the module is switched off or the app exits. Release everything.</summary>
    void Stop();

    /// <summary>Builds the panel. Called on open; the panel is dropped on close.</summary>
    FrameworkElement CreatePanel(IPanelContext panel);
}

/// <summary>
/// A module that undoes something outside Wipriss when the user switches it off (not when the app exits).
/// Called on the UI thread right before <see cref="IModule.Stop"/>.
/// </summary>
public interface ISwitchOffAware
{
    void SwitchedOff();
}

/// <summary>
/// A module that leaves something in Windows or in other programs. Called when Wipriss is uninstalled, on an instance
/// that was never started. Removes only what points to this copy of Wipriss.
/// </summary>
public interface IUninstallAware
{
    /// <param name="wasOn">The module was switched on in settings.</param>
    void RemoveTraces(bool wasOn);
}

/// <summary>What the app offers to modules.</summary>
public interface IModuleHost
{
    Dispatcher Dispatcher { get; }

    /// <summary>Opens a module's panel under the island.</summary>
    void OpenPanel(string moduleId);

    /// <summary>
    /// Give memory back to Windows once the UI is idle. Call after closing a window that held big data
    /// (a screenshot, a document): the garbage collector alone may keep it for a long time.
    /// </summary>
    void TrimMemory();
}

/// <summary>The window a panel lives in.</summary>
public interface IPanelContext
{
    void Close();

    /// <summary>Keeps the panel open while a dialog (e.g. Save As) takes the focus. Dispose to release.</summary>
    IDisposable KeepOpen();
}

/// <summary>How the app creates a module. The factory runs only when the module is switched on,
/// so a switched-off module never even loads its code.</summary>
public sealed record ModuleRegistration(string Id, Func<IModule> Create);

/// <summary>
/// A module that takes files dropped on the island (later also from the Explorer menu).
/// <see cref="CanOpen"/> looks at the name only and must be instant: it runs while a file is dragged.
/// </summary>
public interface IFileTarget
{
    bool CanOpen(string path);

    /// <summary>Takes the files and opens the module's panel with them.</summary>
    void OpenFiles(IReadOnlyList<string> paths);
}
