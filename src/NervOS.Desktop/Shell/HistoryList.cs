using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace NervOS.Desktop.Shell;

// Expose the actual row buttons and labels instead of opaque data-item peers.
public sealed class HistoryList : ItemsControl
{
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
