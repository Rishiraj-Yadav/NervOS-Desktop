using NervOS.Application.Ports;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    private string? sourceName;
    private long sourceBytes;
    public bool HasDocument => sourceName != null;
    public string SourceLabel => HasDocument
        ? $"{sourceName} · {sourceBytes:N0} bytes · The model receives the edited text and instructions. The filename stays with the local result."
        : "";
    public string DraftLabel => $"Editable text · {draft.Length:N0} / 20,000 characters";

    public Task ImportDropAsync(System.Windows.IDataObject data, Func<bool>? confirmReplacement = null) =>
        data.GetData(System.Windows.DataFormats.FileDrop, false) is string[] files
            ? ImportAsync(files, confirmReplacement) : Task.CompletedTask;

    public async Task ImportAsync(string[] paths, Func<bool>? confirmReplacement = null)
    {
        if (!Managing || !Editing) return;
        draftVersion++;
        DiscardReview();
        if (!AcceptsDocuments || paths.Length != 1)
        {
            Message = AcceptsDocuments ? "Choose one local PDF or TXT file." : "This agent accepts typed or pasted text only.";
            Refresh();
            return;
        }
        if ((HasDocument || draft.Length > 0) && confirmReplacement?.Invoke() != true)
        {
            Message = "Draft kept. Review it again before sending.";
            Refresh();
            return;
        }
        Busy = true;
        Message = "Reading the selected document locally…";
        Refresh();
        try
        {
            var input = await Task.Run(() => session.ReadDocument(paths[0]));
            sourceName = input.Name;
            sourceBytes = input.Bytes;
            draft = input.Text;
            Message = "Check the extracted text and reading order before review.";
        }
        catch (DocumentException e) { Message = e.Message; }
        finally { Busy = false; Refresh(); }
    }

    public void RemoveDocument()
    {
        if (Busy) return;
        sourceName = null;
        draft = "";
        ResetReview();
    }

    private readonly Dictionary<string, string> recentExports = [];
    public bool HasExport(AgentRow row) => recentExports.ContainsKey(row.Id);
    public bool ShowExport(AgentRow row) => recentExports.TryGetValue(row.Id, out var path) && session.RevealExport(path);

    public async Task<ExportState> ExportAsync(bool saved, string? path, Func<bool> confirm)
    {
        if (Busy || path == null) return ExportState.Cancelled;
        var output = saved ? SavedText : Output;
        var entry = saved ? Opened : null;
        var owner = entry == null ? Key(current) : Key(entry);
        Busy = true;
        Refresh();
        try
        {
            var result = await Task.Run(() => session.Export(path, output, entry, false));
            if (result == ExportState.Confirm)
                result = confirm() ? await Task.Run(() => session.Export(path, output, entry, true)) : ExportState.Cancelled;
            if (result == ExportState.Saved && (saved || !Unsaved)) recentExports[owner] = path;
            var feedback = result switch
            {
                ExportState.Saved => "Export saved.",
                ExportState.NewFileRequired => "Choose a new filename to protect the original document.",
                ExportState.Cancelled => "Export cancelled.",
                _ => "Couldn’t export. Choose a writable local folder and a .txt or .md filename."
            };
            if (saved) HistoryMessage = feedback;
            else Message = feedback;
            return result;
        }
        finally { Busy = false; Refresh(); }
    }
}
