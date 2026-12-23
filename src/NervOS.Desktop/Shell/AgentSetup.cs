using System.Globalization;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public bool NewFromScratch { get; private set; }
    public bool AdvancedOpen { get; set; }
    public ProfileIcon[] Icons { get; } = Enum.GetValues<ProfileIcon>();
    public ProfileIcon SelectedIcon { get; set; }
    public bool StatisticsEnabled { get; set; }
    public bool MetadataEnabled { get; set; }
    public bool ExtractionEnabled { get; set; }
    public bool ExternalEnabled { get; set; }
    public string CallCap { get; set; } = "";
    public string TimeoutCap { get; set; } = "";
    public string DayCap { get; set; } = "";
    public string MonthCap { get; set; } = "";

    public string EditorHint => EditorTarget == null ? LocalOnly && EditorTargets.Count == 0
        ? "Local-only mode is on. Check Ollama in Connection settings, then return here."
        : "Choose a model. You can connect it later." :
        session.Models.CanUse(EditorTarget) ? EditorTarget.Local ? "Ready on this PC." : "Cloud model ready. Review each request before sending." :
        "Needs setup. Save now and connect this model before your first task.";

    private static string ShowCaps(int calls, int seconds, decimal day, decimal month)
    {
        var parts = new List<string>();
        if (calls > 0) parts.Add($"{calls} calls/day");
        if (seconds > 0) parts.Add($"{seconds} seconds/task");
        if (day > 0) parts.Add($"{Money(day)}/day");
        if (month > 0) parts.Add($"{Money(month)}/month");
        return parts.Count == 0 ? "No additional limits" : string.Join("  ·  ", parts);
    }

    public string SharedCaps => $"Shared across all agents  ·  {ShowCaps(Policy.DailyCalls, Policy.Seconds, Policy.DailyUsd, Policy.MonthlyUsd)}";
    public string RatesHint => Policy.Priced ? "Cloud budgets use estimated costs at your System Monitor rates." :
        "Cloud budgets block requests until you set both prices in System Monitor. Local requests have no cloud cost.";

    public void UseStarter(Template template)
    {
        if (!ShowEditor || !NewFromScratch || Busy) return;
        var info = template.Describe();
        Purpose = info.Purpose;
        Prompt = info.Prompt;
        SelectedIcon = template switch { Template.Study => ProfileIcon.Book, Template.Document => ProfileIcon.Document, _ => ProfileIcon.Pencil };
        EditorMessage = "";
        Refresh();
    }

    private void LoadOptions(AgentOptions options)
    {
        AdvancedOpen = false;
        SelectedIcon = options.Icon;
        StatisticsEnabled = !options.Blocked.HasFlag(BlockedTools.Statistics);
        MetadataEnabled = !options.Blocked.HasFlag(BlockedTools.FileDetails);
        ExtractionEnabled = !options.Blocked.HasFlag(BlockedTools.Extract);
        ExternalEnabled = !options.Blocked.HasFlag(BlockedTools.External);
        CallCap = options.DailyCalls == 0 ? "" : options.DailyCalls.ToString();
        TimeoutCap = options.Seconds == 0 ? "" : options.Seconds.ToString();
        DayCap = options.DailyUsd == 0 ? "" : options.DailyUsd.ToString("0.######");
        MonthCap = options.MonthlyUsd == 0 ? "" : options.MonthlyUsd.ToString("0.######");
    }

    private AgentOptions ReadOptions(out string? error)
    {
        static int Count(string input) => string.IsNullOrWhiteSpace(input) ? 0 :
            int.TryParse(input.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var n) && n > 0 ? n : -1;
        static decimal MoneyValue(string input) => string.IsNullOrWhiteSpace(input) ? 0 :
            decimal.TryParse(input.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var n) && n > 0 ? n : -1;
        var blocked = (StatisticsEnabled ? 0 : BlockedTools.Statistics) | (MetadataEnabled ? 0 : BlockedTools.FileDetails) |
            (ExtractionEnabled ? 0 : BlockedTools.Extract) | (ExternalEnabled ? 0 : BlockedTools.External);
        var options = new AgentOptions(SelectedIcon, blocked, Count(CallCap), Count(TimeoutCap), MoneyValue(DayCap), MoneyValue(MonthCap));
        error = options.Valid ? null : options.DailyCalls is < 0 or > 1000000 ? "Daily calls must be a whole number from 1 to 1,000,000 or blank." :
            options.Seconds is < 0 or > 86400 ? "Task duration must be 1 to 86,400 seconds or blank." :
            "Enter positive USD budgets up to 1,000,000 with at most six decimal places, or leave them blank.";
        if (error != null) AdvancedOpen = true;
        return options;
    }
}
