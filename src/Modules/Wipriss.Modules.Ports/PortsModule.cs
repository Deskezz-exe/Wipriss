using System.Windows;
using Wipriss.Core.Modules;

namespace Wipriss.Modules.Ports;

/// <summary>
/// The ports your programs and agents opened, as a tab inside the island, with a stop button in front of each.
/// Nothing runs in the background: the list refreshes every 2 seconds only while the tab is shown.
/// </summary>
public sealed class PortsModule : IModule, IIslandPage
{
    private readonly PortCollector _collector = new();

    public ModuleInfo Info { get; } = ModuleCatalog.Get("ports");

    public Size PanelSize => new(720, 520);

    public string Summary => "";

    public string PageId => "ports";

    public void Start(IModuleHost host) { }

    public void Stop() { }

    public FrameworkElement CreatePage() => new PortsPage(_collector);

    public FrameworkElement CreatePanel(IPanelContext panel) => new PortsPage(_collector);
}
