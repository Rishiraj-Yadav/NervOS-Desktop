using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed record Choice(AgentProfile? Agent, Template Template = Template.Writing)
    {
        public override string ToString() => Agent?.ToString() ?? Template.Describe().Name;
    }

    private Choice current = new(null);
    private bool concise;
    private Destination? builtInTarget;
    private AgentProfile? editingAgent;
    public IReadOnlyList<Choice> Choices { get; private set; } = [];
    public IReadOnlyList<Destination> Targets { get; private set; } = [];
    public IReadOnlyList<Destination> EditorTargets { get; private set; } = [];
    public bool AllowDocuments { get; set; }
    public bool AcceptsDocuments => current.Agent?.AllowDocuments ?? true;
    public bool LocalOnly => session.Models.LocalOnly;
    public bool CloudAllowed => !LocalOnly && !ChangingPrivacy && Idle;
    public string KeyLifetime => session.Models.Connection == null ? "Connect one OpenAI or Gemini model." :
        session.Models.Connection.Remember ? "Key remembered with Windows user protection." :
        session.Models.Connected ? "Key available for this session only." : "Session key unavailable. Connect again to use cloud models.";
    public string PrivacyAction => LocalOnly ? "Allow cloud connections" : "Enable local-only mode";
    public string PrivacyState => LocalOnly ? "Local-only · Cloud blocked" : "Cloud by approval";
    public string LocalMessage { get; private set; } = "Start Ollama with cloud disabled, then check for installed text models.";
    public bool Discovering { get; private set; }
    public bool ChangingPrivacy { get; private set; }
    public bool Managing => !Busy && !Comparing && !EditorOpen;
    public bool EditorOpen { get; private set; }
    public bool TaskVisible => !EditorOpen || Unsaved;
    public bool ShowEditor => EditorOpen && !Unsaved;
    public bool Custom => current.Agent != null;
    public bool BuiltIn => !Custom;
    public string AgentTitle => current.ToString();
    public string ToggleLabel => current.Agent?.Enabled == false ? "Enable" : "Disable";
    public string Name { get; set; } = "";
    public string Purpose { get; set; } = "";
    public string Prompt { get; set; } = "";
    private Destination? editorTarget;
    public Destination? EditorTarget
    {
        get => editorTarget;
        set
        {
            if (editorTarget == value) return;
            editorTarget = value;
            PropertyChanged?.Invoke(this, new(nameof(EditorTarget)));
            PropertyChanged?.Invoke(this, new(nameof(EditorHint)));
        }
    }
    private Guid? justSaved;
    public string SavedNotice => justSaved != null && current.Agent?.Id == justSaved && !HasDraft && !Comparing
        ? !current.Agent.Enabled ? "Saved. Enable this agent to use it." :
            Ready ? "Saved. Enter a task below to try your agent." : "Saved. Connect the selected model to try your agent."
        : "";
    public string EditorMessage { get; private set; } = "";
    public bool CopyWithDraft => EditorOpen && editingAgent == null && !NewFromScratch && HasDraft;
    public string EditorTitle => transition is { } change ? change.Rollback ? "Restore a version" : "Update this agent" : Installing ? "Install an agent" : editingAgent == null ? "New agent" : "Edit agent";
    public bool Concise
    {
        get => BuiltIn && concise;
        set
        {
            if (!BuiltIn || !Managing || concise == value) return;
            concise = value;
            ResetReview();
        }
    }

    public string OutputDescription => current.Template switch
    {
        Template.Study => "Lecture slides → revision notes, 10 questions and an answer key",
        Template.Document => "Meeting notes → summary, decisions, action items and open questions",
        _ => "Draft email → a clearer rewrite that keeps your tone"
    };

    public string ConciseLabel => current.Template switch
    {
        Template.Study => "Use short notes and one-sentence answers",
        Template.Document => "Use a two-sentence summary and bullets",
        _ => "Make the rewrite more concise"
    };

    public bool HasWork => !EmptyHistory || Sending;
    private bool ShowWelcome => !HasWork && !HasConnection && session.Models.LocalModels.Count == 0;
    public string HomeTitle => ShowWelcome ? "Welcome to NervOS" : "Home";
    public string HomeGuidance => ShowWelcome
        ? "Try a prerecorded example offline or connect a model. Review the text and destination before each run. Saved results and filenames may contain sensitive information."
        : "Choose an assistant for your next task or open saved results offline.";
    public string StorageSummary => $"Saved results {Results.Count()}  ·  Tasks {History.Count}  ·  Custom agents {session.Agents.Profiles.Count}";
    public string TaskAction => Unsaved ? "Recover result" : EditorOpen ? "Resume editing" :
        HasDocument || Draft.Length > 0 ? "Resume draft" : "New task";

    public string Details
    {
        get
        {
            var last = History.FirstOrDefault(t => Key(t) == Key(current));
            var purpose = current.Agent?.Description ?? current.Template.Describe().Purpose;
            var activity = last == null ? "No tasks yet" : $"Last task · {last.UpdatedUtc.ToLocalTime():g} · {last.Status}";
            return $"{purpose}\n{AgentProfile.Input}{(AcceptsDocuments ? " or one PDF / TXT" : "")} · {activity}".Trim();
        }
    }

    public Choice Current
    {
        get => current;
        set
        {
            if (value == null || current == value || !Managing) return;
            concise = false;
            current = value;
            ResetReview();
        }
    }

    public Destination? BuiltInTarget
    {
        get => builtInTarget;
        set
        {
            if (value == null || builtInTarget == value || !Managing) return;
            builtInTarget = value;
            ResetReview();
        }
    }

    public Destination? Target => current.Agent?.Target ?? builtInTarget;
    public string DestinationLabel => Target == null ? "Choose a model" : $"{Target}" +
        (Ready ? "  ·  Ready" : "  ·  Unavailable");
    public bool Local => Target?.Local == true;
    public string ReviewTitle => Local ? "Review this local request" : "Review this cloud request";
    public string Disclosure => Local
        ? "The text above goes to Ollama at 127.0.0.1. NervOS cannot control other network activity by a local service."
        : "The provider may retain this text and charge for this request. Only the result and task details are saved locally.";
    public string OpenLabel => Opened?.IsRewrite == true ? "Saved rewrite" : "Saved result";
    public string CopyLabel => Opened?.IsRewrite == true ? "Copy saved rewrite" : "Copy saved result";
    public string OutputLabel => Custom || current.Template != Template.Writing ? "Result" : "Rewrite";

    private void ResetReview()
    {
        justSaved = null;
        draftVersion++;
        DiscardReview();
        Message = "";
        Refresh();
    }

    private void RefreshTargets()
    {
        Targets = (LocalOnly ? Enumerable.Empty<Destination>() : Destination.Supported)
            .Concat(session.Models.LocalModels).ToList();
        if (builtInTarget != null && !Targets.Contains(builtInTarget)) builtInTarget = null;
        if (!EditorOpen) return;
        EditorTargets = EditorTarget != null && !Targets.Contains(EditorTarget) ? [EditorTarget, .. Targets] : Targets;
    }

    private IReadOnlyList<AgentIdentity>? registered;

    private void RefreshProfiles(Guid? select)
    {
        registered = session.Registry.Instances;
        Choices = registered.Where(a => a.Runtime == AgentRuntime.Model)
            .Select(a => new Choice(a.Profile, a.Template!.Value)).ToArray();
        mailAgent = Choices.FirstOrDefault(c => c.Agent?.Id == mailAgent.Agent?.Id && c.Template == mailAgent.Template) ?? Choices[0];
        externalAgent = Choices.FirstOrDefault(c => c.Agent?.Id == externalAgent.Agent?.Id && c.Template == externalAgent.Template) ?? Choices[0];
        ResetFields();
        RebuildFilters();
        concise = false;
        current = Choices.FirstOrDefault(c => c.Agent?.Id == select) ?? Choices[0];
    }

    public async Task TogglePrivacyAsync()
    {
        if (ChangingPrivacy) return;
        ChangingPrivacy = true;
        var enable = !LocalOnly;
        if (enable) ClearListings();
        if (enable && CanDisconnectApp) DisconnectCompanion();
        review = null;
        consent = false;
        Refresh();
        try
        {
            ConnectionMessage = Explain(await Task.Run(() => session.Models.SetLocalOnly(enable)));
            LocalMessage = enable ? "New cloud requests are blocked. A request already sent may still be processed or billed. Check Ollama, choose a local model and review again." :
                "Cloud requests still require a verified connection and approval.";
        }
        catch (StorageException)
        {
            LocalMessage = "Could not save privacy settings. Check storage and verify the mode before restarting.";
        }
        finally
        {
            ChangingPrivacy = false;
            RefreshTargets();
            Refresh();
        }
    }

    public async Task DiscoverAsync()
    {
        if (Busy) return;
        DiscardReview();
        Busy = Discovering = true;
        check = new CancellationTokenSource();
        LocalMessage = "Checking local models…";
        Refresh();
        try
        {
            var result = await session.Models.DiscoverAsync(check.Token);
            RefreshTargets();
            LocalMessage = result == Failure.None
                ? $"Available in My Agents · {string.Join(", ", session.Models.LocalModels.Select(m => m.Model))}"
                : Explain(result);
        }
        finally
        {
            check.Dispose();
            check = null;
            localChecked = true;
            Busy = Discovering = false;
            Refresh();
        }
    }

    public void Edit(bool blank, bool duplicate)
    {
        if (!Managing) return;
        draftVersion++;
        DiscardReview();
        transition = null;
        installing = null;
        PackageReviewed = false;
        editingAgent = blank || duplicate ? null : current.Agent;
        Name = blank ? "" : duplicate ? $"{AgentTitle} copy" : current.Agent!.Name;
        Purpose = blank ? "" : current.Agent?.Description ?? current.Template.Describe().Purpose;
        Prompt = blank ? "" : Instructions;
        AllowDocuments = !blank && AcceptsDocuments;
        LoadOptions(blank ? new AgentOptions(Blocked: BlockedTools.External) : current.Agent?.Options ?? default);
        NewFromScratch = blank;
        EditorTarget = blank ? Targets.FirstOrDefault(session.Models.CanUse) : Target;
        EditorTargets = EditorTarget != null && !Targets.Contains(EditorTarget) && editingAgent != null
            ? [EditorTarget, .. Targets] : Targets;
        if (EditorTarget != null && !EditorTargets.Contains(EditorTarget)) EditorTarget = null;
        EditorMessage = "";
        EditorOpen = true;
        Refresh();
    }

    public void CloseEditor()
    {
        transition = null;
        installing = null;
        PackageReviewed = false;
        EditorOpen = false;
        Prompt = Name = Purpose = "";
        editingAgent = null;
        ResetReview();
    }

    public async Task SaveAsync()
    {
        if (!EditorOpen || Busy) return;
        var validation = AgentProfile.Validate(Name, Purpose, Prompt, EditorTarget);
        var settings = ReadOptions(out var error);
        validation ??= error;
        if (validation != null) { EditorMessage = validation; Refresh(); return; }
        Busy = true;
        Refresh();
        try
        {
            var change = transition;
            var package = installing;
            var reviewed = PackageReviewed;
            var (agent, name, purpose, prompt, target, documents) = (editingAgent, Name, Purpose, Prompt, EditorTarget!, AllowDocuments);
            var saved = await Task.Run(() => change != null
                ? session.Agents.ApplyChange(change, reviewed, name, purpose, prompt, target, documents, settings)
                : package == null
                ? session.Agents.SaveProfile(agent, name, purpose, prompt, target, documents, settings)
                : session.Agents.Install(package, reviewed, name, purpose, prompt, target, documents, settings));
            if (editingAgent == null)
            {
                draft = "";
                sourceName = null;
            }
            RefreshProfiles(saved.Id);
            CloseEditor();
            justSaved = saved.Id;
            LibraryNotice = "";
        }
        catch (PackageException e) { EditorMessage = e.Message; }
        catch (ArgumentException e) { EditorMessage = e.Message; }
        catch (StorageException) { EditorMessage = "Couldn’t save this profile. Check storage and try again."; }
        finally { Busy = false; Refresh(); }
    }

    public async Task UpdateProfileAsync(bool remove)
    {
        if (!Managing || current.Agent is not { } agent) return;
        DiscardReview();
        Busy = true;
        Refresh();
        try
        {
            if (remove) await Task.Run(() => session.Agents.Remove(agent));
            else await Task.Run(() => session.Agents.SetEnabled(agent, !agent.Enabled));
            RefreshProfiles(remove ? null : agent.Id);
            Message = remove ? "Agent removed. Previous results are still available." : "";
        }
        catch (StorageException) { Message = "Couldn’t update the profile. Check storage and try again."; }
        finally { Busy = false; Refresh(); }
    }
}
