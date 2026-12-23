using System.Windows;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    private AgentPackage? installing;
    private AgentPackage? Definition => installing ?? editingAgent?.Package;
    public bool Installing => installing != null;
    private object? approvedPackage;
    private object PackageChoices => (transition, installing, Name, Purpose, Prompt, EditorTarget, SelectedIcon, AllowDocuments,
        StatisticsEnabled, MetadataEnabled, ExtractionEnabled, ExternalEnabled, CallCap, TimeoutCap, DayCap, MonthCap);
    public bool PackageReviewed
    {
        get => approvedPackage?.Equals(PackageChoices) == true;
        set
        {
            approvedPackage = value ? PackageChoices : null;
            PropertyChanged?.Invoke(this, new(nameof(CanSaveEditor)));
        }
    }
    public bool CanSaveEditor => !Installing || PackageReviewed;
    public string SaveLabel => transition is { } change ? change.Rollback ? "Restore version" : "Update agent" : Installing ? "Install agent" : "Save agent";
    public string PackageSource => Definition is { } p ? $"{p.Source}\nOriginal template  ·  {p.Name}\nPackage ID  ·  {p.Id}" : "";
    public string PackageAccessHint => Definition == null ? "" :
        "Only the optional access listed above can be enabled." +
        (MayUseDocuments ? " A selected file can be included in your reviewed input." : "") +
        (MayUseExternal ? " External tools can change files or send data outside this PC." : "");
    public string PackageRequests => Definition is { } p ? $"Required  ·  Reviewed text and a model you choose\nOptional  ·  {p.Requests}" : "";
    public bool MayUseDocuments => Definition?.Documents ?? true;
    public bool MayUseStatistics => Definition?.Available.HasFlag(BlockedTools.Statistics) ?? true;
    public bool MayUseMetadata => Definition?.Available.HasFlag(BlockedTools.FileDetails) ?? true;
    public bool MayUseExtraction => Definition?.Available.HasFlag(BlockedTools.Extract) ?? true;
    public bool MayUseExternal => Definition?.Available.HasFlag(BlockedTools.External) ?? true;
    public string PackageMessage { get; private set; } = "";

    public bool OpenPackage(string path)
    {
        try
        {
            if (!CanReviewTemplate()) return false;
            var package = packageFiles?.ReadPackage(path) ?? throw new PackageException("Package files are unavailable.");
            return ReviewTemplate(package);
        }
        catch (PackageException ex)
        {
            PackageMessage = ex.Message;
            Refresh();
            return false;
        }
    }

    public bool ReviewTemplate(AgentPackage package)
    {
        if (!CanReviewTemplate()) return false;
        Edit(true, false);
        installing = package;
        NewFromScratch = false;
        EditorTarget = null;
        Name = package.Name;
        for (var index = 2; session.Agents.Profiles.Any(p => p.Name.Equals(Name, StringComparison.OrdinalIgnoreCase)) ||
            Enum.GetValues<Template>().Any(t => t.Describe().Name.Equals(Name, StringComparison.OrdinalIgnoreCase)) ||
            OrganizerPolicy.Name.Equals(Name, StringComparison.OrdinalIgnoreCase); index++)
        {
            var suffix = $" ({index})";
            var length = Math.Min(package.Name.Length, 80 - suffix.Length);
            if (char.IsHighSurrogate(package.Name[length - 1])) length--;
            Name = package.Name[..length].TrimEnd() + suffix;
        }
        Purpose = package.Purpose;
        Prompt = package.Instructions;
        AllowDocuments = false;
        LoadOptions(new(Blocked: AgentPackage.AllTools));
        AdvancedOpen = true;
        PackageMessage = "";
        Refresh();
        return true;
    }

    private AgentProfile? shareProfile;
    public string ShareName { get; set; } = "";
    public string SharePublisher { get; set; } = "";
    public string SharePurpose { get; set; } = "";
    public string ShareInstructions { get; set; } = "";
    public string ShareMessage { get; private set; } = "";
    private object? approvedExport;
    private object SharedFields => (shareProfile, SharePublisher, ShareName, SharePurpose, ShareInstructions);
    public bool ShareReviewed
    {
        get => approvedExport?.Equals(SharedFields) == true;
        set => approvedExport = value ? SharedFields : null;
    }
    public string ShareTools { get; private set; } = "";

    public bool BeginShare(AgentProfile profile)
    {
        if (!session.Agents.Profiles.Contains(profile)) return false;
        shareProfile = profile;
        SharePublisher = "Local author";
        ShareName = profile.Name;
        SharePurpose = profile.Description;
        ShareInstructions = profile.Instructions;
        ShareTools = "Optional access listed  ·  " + AgentPackage.FromProfile(profile).Requests;
        ShareMessage = "";
        ShareReviewed = false;
        Refresh();
        return true;
    }

    public void ClearShare()
    {
        shareProfile = null;
        SharePublisher = ShareName = SharePurpose = ShareInstructions = ShareTools = ShareMessage = "";
        ShareReviewed = false;
        Refresh();
    }

    public bool SavePackage(string path)
    {
        try
        {
            if (!ShareReviewed || shareProfile == null || !session.Agents.Profiles.Contains(shareProfile))
                throw new PackageException("Reopen the current agent and check the text before sharing.");
            if (packageFiles == null) throw new PackageException("Package files are unavailable.");
            var package = AgentPackage.ForSharing(shareProfile, SharePublisher, ShareName, SharePurpose, ShareInstructions);
            packageFiles.WritePackage(path, package);
            ShareMessage = "Package saved. Only share it with people you trust.";
            ShareReviewed = false;
            Refresh();
            return true;
        }
        catch (PackageException ex)
        {
            ShareMessage = ex.Message;
            Refresh();
            return false;
        }
    }
}

public partial class MainWindow
{
    private const string PackageFilter = "NervOS agent package (*.nervos)|*.nervos";

    private void RecheckPackage(object sender, RoutedEventArgs e)
    {
        if (InstallCheck != null && e.OriginalSource != InstallCheck && InstallCheck.IsChecked == true)
            InstallCheck.IsChecked = false;
    }

    private void RecheckShare(object sender, RoutedEventArgs e)
    {
        if (ShareCheck?.IsChecked == true) ShareCheck.IsChecked = false;
    }

    private void InstallPackage(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Filter = PackageFilter,
            DereferenceLinks = false,
            AddToRecent = false
        };
        if (picker.ShowDialog(this) == true) ReviewPackage(picker.FileName);
    }

    internal void ReviewPackage(string path)
    {
        if (!Writing.OpenPackage(path)) { PackageError.BringIntoView(); return; }
        EnterPackageEditor();
    }

    private void EnterPackageEditor()
    {
        StartWriting(this, new());
        Dispatcher.InvokeAsync(() => { SetupName.Focus(); Page.ScrollToTop(); },
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ExportPackage(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) ShowPackageExport(row);
    }

    private void ShowPackageExport(WritingViewModel.AgentRow row)
    {
        if (row.Registration.Identity.Profile is not { } profile || !Writing.BeginShare(profile)) return;
        SwitchPanel(SharePanel);
        ShareAuthor.Focus();
    }

    private void SavePackageFile(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.SaveFileDialog
        {
            FileName = "Agent.nervos",
            DefaultExt = ".nervos",
            Filter = PackageFilter,
            DereferenceLinks = false,
            AddToRecent = false,
            OverwritePrompt = false
        };
        if (picker.ShowDialog(this) == true)
        {
            Writing.SavePackage(picker.FileName);
            ShareStatus.BringIntoView();
        }
    }
}
