using System.Windows;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed record TemplateRow(CatalogItem Item, string Copies, string Dependencies)
    {
        public AgentPackage Package => Item.Package;
        public string Label => $"{Item.Category}  ·  v{Package.Version}  ·  {(Item.Bundled ? "Included with NervOS" : Package.Publisher + " (unverified)")}";
        public string Needs => "Text model  ·  Optional access: " + Package.Requests;
        public bool Saved => !Item.Bundled;
        public bool Removable => Saved && Dependencies == "";
        public string Reason => Saved && Dependencies != "" ? "Kept for installed copies or rollback: " + Dependencies : "";
    }

    public string[] Categories { get; } = ["All categories", "Study", "Work", "Writing", "Saved"];
    private string query = "";
    private string category = "All categories";
    public string CatalogQuery
    {
        get => query;
        set { if (query != value) { query = value ?? ""; FilterCatalog(); } }
    }
    public string Category
    {
        get => category;
        set { if (value != null && category != value) { category = value; FilterCatalog(); } }
    }

    public IReadOnlyList<TemplateRow> Templates { get; private set; } = [];
    public string LibraryNotice { get; private set; } = "";
    public string CatalogCount => Templates.Count switch
    {
        0 => "No matching templates. Clear the filters or save a local template from an installed agent.",
        1 => "1 template",
        _ => $"{Templates.Count} templates"
    };

    private void FilterCatalog()
    {
        Templates = session.Agents.Catalog.Where(item => (category == Categories[0] || item.Category == category) &&
            Contains($"{item.Package.Name} {item.Package.Purpose} {item.Package.Publisher} {item.Category}", query))
            .Select(item =>
            {
                var installed = session.Agents.Profiles.Where(p => p.Package is { } definition &&
                    PackageChange.SameFamily(item.Package, definition)).ToList();
                var copies = string.Join("  ·  ", installed.Select(p => $"{p.Name} v{p.Package!.Version}"));
                return new TemplateRow(item, copies == "" ? "" : "Installed: " + copies,
                    item.Bundled ? "" : string.Join(", ", session.Agents.Dependents(item.Package)));
            }).ToArray();
        PropertyChanged?.Invoke(this, new(nameof(Templates)));
        PropertyChanged?.Invoke(this, new(nameof(CatalogCount)));
    }

    public void BrowseTemplates()
    {
        LibraryNotice = "";
        FilterCatalog();
        Refresh();
    }

    private bool CanReviewTemplate()
    {
        if (Managing && !HasDraft && !Unsaved) return true;
        PackageMessage = LibraryNotice = EditorOpen ? "Return to My Agents and resume editing to finish or cancel setup." :
            "Finish or clear your current work before opening a package.";
        Refresh();
        return false;
    }

    private AgentProfile? selectedVersion;
    private PackageChange? transition;
    public bool ChangingVersion => transition != null;
    public string VersionName => selectedVersion?.Name ?? "";
    public string CurrentVersion => selectedVersion?.Package is { } package ? $"{package.Source}\nPackage ID  ·  {package.Id}" : "";
    public string PreviousLabel => selectedVersion?.Previous is { } previous ? $"Restore v{previous.Package.Version}" : "";
    public bool HasPrevious => selectedVersion?.Previous != null;
    public bool CanKeep => selectedVersion?.Package is { } package && !session.Agents.Catalog.Any(i => i.Package == package);
    public AgentPackage? NextVersion => selectedVersion?.Package is { } package
        ? session.Agents.Catalog.Select(i => i.Package).Where(p => PackageChange.Newer(p, package))
            .OrderByDescending(p => Version.Parse(p.Version)).FirstOrDefault() : null;
    public bool HasUpdate => NextVersion != null;
    public string UpdateLabel => NextVersion is { } next ? $"Review v{next.Version}" : "";
    public string UpdateHint => HasUpdate ? "A newer version is available in your library." :
        "No newer version in your library. You can also check a local .nervos file.";
    public string ChangeSummary => transition is { } change
        ? $"v{change.Original.Package!.Version}  →  v{change.Candidate.Version}\nNew optional access  ·  {change.Added}\nRemoved access  ·  {change.Removed}" : "";
    public string OldPrompt => transition?.Original.Instructions ?? "";
    public string IncomingPrompt => transition is { Rollback: true } change ? change.Instructions : transition?.Candidate.Instructions ?? "";
    public string IncomingLabel => transition?.Rollback == true ? "Previous instructions" : "Incoming template";
    public string ChangeHint => transition == null ? "" : transition.Rollback ?
        "This restores your previous instructions and purpose. Your current model and limits stay selected. Review access again. This uses the rollback copy." :
        (transition.CustomPrompt ? "Your edited instructions are kept below. Compare them with the new template. " : "") +
        "New access starts off. This saves one rollback copy, replacing any earlier one. Other agents stay on their version.";
    public bool UseTemplateAvailable => transition is { Rollback: false, CustomPrompt: true };
    public void UseTemplateInstructions()
    {
        if (!UseTemplateAvailable || Busy) return;
        PackageReviewed = false;
        Prompt = IncomingPrompt;
        Refresh();
    }

    public bool FreshInstall => Installing && !ChangingVersion;

    public void SelectVersion(AgentProfile profile)
    {
        selectedVersion = profile;
        LibraryNotice = "";
        Refresh();
    }

    public void SaveToLibrary() => LibraryAction(() =>
    {
        if (selectedVersion == null) throw new PackageException("Open the agent again.");
        session.Agents.KeepTemplate(selectedVersion);
    }, "Saved the original package in Templates under Saved.");

    public void ForgetTemplate(AgentPackage package) => LibraryAction(() => session.Agents.RemoveTemplate(package),
        "Removed from the library. The original file is unchanged.");

    private void LibraryAction(Action action, string success)
    {
        try { action(); LibraryNotice = success; FilterCatalog(); }
        catch (PackageException ex) { LibraryNotice = ex.Message; }
        catch (StorageException) { LibraryNotice = "Could not change the library. Check local storage."; }
        Refresh();
    }

    public bool ReviewChange(bool rollback, string? file = null)
    {
        if (!CanReviewTemplate()) return false;
        try
        {
            if (selectedVersion is not { } profile || !session.Agents.Profiles.Contains(profile))
                throw new PackageException("This agent changed. Reopen it from My Agents.");
            var candidate = rollback ? profile.Previous?.Package : file == null ? NextVersion : packageFiles?.ReadPackage(file);
            if (candidate == null) throw new PackageException("There is no version to review.");
            var change = new PackageChange(profile, candidate, rollback);
            Edit(true, false);
            editingAgent = profile;
            transition = change;
            installing = candidate;
            NewFromScratch = false;
            Name = profile.Name;
            Purpose = change.Purpose;
            Prompt = change.Instructions;
            AllowDocuments = change.Documents;
            LoadOptions(change.Options);
            AdvancedOpen = true;
            EditorTarget = Targets.Contains(profile.Target) ? profile.Target : null;
            LibraryNotice = "";
            Refresh();
            return true;
        }
        catch (PackageException ex) { LibraryNotice = ex.Message; Refresh(); return false; }
    }
}

public partial class MainWindow
{
    private void BrowseLibrary(object sender, RoutedEventArgs e)
    {
        Writing.BrowseTemplates();
        SwitchPanel(CatalogPanel);
        LibrarySearch.Focus();
    }

    private void ClearLibraryFilters(object sender, RoutedEventArgs e)
    {
        LibrarySearch.Clear();
        CategoryPicker.SelectedIndex = 0;
        LibrarySearch.Focus();
    }

    private void InstallTemplate(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: WritingViewModel.TemplateRow row } && Writing.ReviewTemplate(row.Package))
            EnterPackageEditor();
        else Page.ScrollToTop();
    }

    private void RemoveTemplate(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: WritingViewModel.TemplateRow row } &&
            Confirm($"Remove {row.Package.Name} v{row.Package.Version} from the library? The original file stays on disk."))
            Writing.ForgetTemplate(row.Package);
        Page.ScrollToTop();
    }

    private void OpenVersions(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender)?.Registration.Identity.Profile is not { Package: not null } profile) return;
        Writing.SelectVersion(profile);
        SwitchPanel(VersionPanel);
    }

    private void UseIncoming(object sender, RoutedEventArgs e)
    {
        if (Confirm("Replace the instructions in this draft with the new template instructions? The installed agent will only change after you save."))
            Writing.UseTemplateInstructions();
    }

    private void KeepPackage(object sender, RoutedEventArgs e) => Writing.SaveToLibrary();
    private void ReviewUpdate(object sender, RoutedEventArgs e)
    {
        string? file = null;
        if (sender == UpdateFile)
        {
            var picker = new Microsoft.Win32.OpenFileDialog
            {
                Filter = PackageFilter,
                DereferenceLinks = false,
                AddToRecent = false
            };
            if (picker.ShowDialog(this) != true) return;
            file = picker.FileName;
        }
        if (Writing.ReviewChange(sender == RestorePackage, file)) EnterPackageEditor();
    }
}
