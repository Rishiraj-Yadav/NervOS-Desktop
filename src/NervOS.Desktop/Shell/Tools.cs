using System.Windows;
using System.Windows.Controls;
using NervOS.Application.Engine;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public partial class MainWindow
{
    private void BackToAgent(object sender, RoutedEventArgs e)
    {
        if (Writing.FromWorkflow)
        {
            ShowBuilder(sender, e);
            return;
        }
        if (ProfilePanel.DataContext is WritingViewModel.AgentRow row && Writing.ResolveAgent(row.Id) != null)
            SwitchPanel(ProfilePanel);
        else DirectoryBack(sender, e);
    }

    private void AskForTool(object sender, RoutedEventArgs e) => Writing.SetAccess(ToolPermission.Ask);
    private void AllowTool(object sender, RoutedEventArgs e) => Writing.SetAccess(ToolPermission.Allowed);
    private void BlockTool(object sender, RoutedEventArgs e) => Writing.SetAccess(ToolPermission.Denied);

    private async void RequestTool(object sender, RoutedEventArgs e)
    {
        var input = Writing.ToolText;
        if (!Writing.TextTool)
        {
            var dialog = DocumentPicker();
            if (Writing.PatchTool) dialog.Filter = "Unified text diff|*.diff;*.patch";
            if (dialog.ShowDialog(this) != true) return;
            input = dialog.FileName;
        }
        if (await Writing.RequestToolAsync(input) && ToolPanel.IsVisible) ShowCenter(sender, e);
    }

    private void ShowCenter(object sender, RoutedEventArgs e)
    {
        Writing.OpenCenter(true);
        Activity.IsSelected = true;
        Page.ScrollToTop();
        ApprovalCenterButton.Focus();
    }
    private void CloseCenter(object sender, RoutedEventArgs e) => Writing.OpenCenter(false);
    private async void DecideTool(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ToolApproval request })
            await Writing.DecideToolAsync(request, sender == ApproveTool);
    }
}
