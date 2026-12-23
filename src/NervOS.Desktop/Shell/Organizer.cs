using System.Windows;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public int AgentCount => session.Registry.Instances.Count;
    public string OrganizerMessage { get; private set; } = "";
    public bool MovesAllowed => session.Tools.Permission(ToolAgent.Organizer, ToolRegistry.Organize) == ToolPermission.Ask;
    public bool CanOrganize => Idle && MovesAllowed && !WaitingForTool;
    public bool CanRestore => session.Tools.CanUndo && CanOrganize;
    public string MoveSetting => MovesAllowed ? "Block file moves" : "Ask before each move";
    public string MoveStatus => MovesAllowed ? "Ask every time" : "File moves are blocked";
    public void ToggleMoves()
    {
        if (Busy) return;
        var pending = PendingTool?.Agent.IsOrganizer == true;
        var mode = MovesAllowed ? ToolPermission.Denied : ToolPermission.Ask;
        if (session.Tools.SetPermission(ToolAgent.Organizer, ToolRegistry.Organize, mode))
            OrganizerMessage = pending ? "Pending move cancelled. Your files stayed in place." : "";
        Refresh();
    }

    public async Task<bool> PreviewMovesAsync(string[]? selection)
    {
        if (!CanOrganize) return false;
        Busy = true;
        OrganizerMessage = "Checking your selection…";
        Refresh();
        try
        {
            var result = await Task.Run(() => selection == null ? session.Tools.RequestUndo() : session.Tools.Organize(selection));
            if (result.Outcome != ToolOutcome.Pending)
            {
                OrganizerMessage = "Choose 1 to 25 files and check that no other approval is pending.";
                return false;
            }
            OrganizerMessage = "";
            ShowDecision(result, OrganizerPolicy.Name);
            return true;
        }
        catch (DocumentException ex) { OrganizerMessage = ex.Message; return false; }
        finally { Busy = false; Refresh(); }
    }
}

public partial class MainWindow
{
    private void OpenOrganizer(object sender, RoutedEventArgs e)
    {
        SwitchPanel(OrganizerPanel);
        if (PickMoves.IsEnabled) PickMoves.Focus();
        else MovePermission.Focus();
    }

    private void ToggleMoves(object sender, RoutedEventArgs e) => Writing.ToggleMoves();

    private async void ChooseMoves(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select files from one folder to preview",
            Multiselect = true,
            AddToRecent = false,
            DereferenceLinks = false,
            Filter = "Supported files|*.pdf;*.txt;*.docx;*.rtf;*.md;*.odt;*.xlsx;*.csv;*.ods;*.pptx;*.odp;*.jpg;*.jpeg;*.png;*.gif;*.webp;*.bmp;*.heic;*.mp3;*.wav;*.flac;*.m4a;*.mp4;*.mkv;*.mov;*.avi;*.zip;*.rar;*.7z"
        };
        if (picker.ShowDialog(this) == true && await Writing.PreviewMovesAsync(picker.FileNames) && OrganizerPanel.IsVisible)
            ShowCenter(sender, e);
    }

    private async void ReviewUndo(object sender, RoutedEventArgs e)
    {
        if (await Writing.PreviewMovesAsync(null)) ShowCenter(sender, e);
    }
}
