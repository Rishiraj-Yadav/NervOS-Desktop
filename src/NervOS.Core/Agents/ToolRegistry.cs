namespace NervOS.Core.Agents;

public enum ToolPermission { Denied, Ask, Allowed }

public sealed record ToolDefinition(string Id, string Name, string Effect, bool RequiresDocument, bool CanAllow)
{
    public override string ToString() => Name;
}

public static class ToolRegistry
{
    public const string External = "mcp.call";
    public const string Organize = "files.organize";
    public const string Statistics = "text.statistics";
    public const string Metadata = "files.metadata";
    public const string Patch = "changes.review";
    public const string Extract = "documents.extract";

    public static IReadOnlyList<ToolDefinition> All { get; } = Array.AsReadOnly<ToolDefinition>([
        new(Statistics, "Text statistics", "Count words, characters and lines in the supplied text.", false, true),
        new(Metadata, "File details", "Show the selected file’s name, type and size.", true, true),
        new(Extract, "Extract text", "Display plain text from one imported PDF or TXT. Check PDF reading order.", true, false),
        new(Patch, "Review a code change", "Count added and removed lines in a unified diff. No code runs and no changes are applied.", true, false),
        new(External, "External tool", "The server receives the inputs below. It may change files or send data elsewhere. Only approve a server you trust.", false, false),
        new(Organize, "Move selected files", "Check each move below. Existing files will never be replaced.", false, false)
    ]);

    public static ToolDefinition? Find(string id) => All.FirstOrDefault(t => t.Id == id);

    public static bool Permits(string id, ToolPermission permission) =>
        Find(id) is { } tool && (permission == ToolPermission.Ask || permission == ToolPermission.Allowed && tool.CanAllow);

    public static bool CanUse(AgentProfile profile, ToolDefinition tool) =>
        profile.Enabled && (!tool.RequiresDocument || profile.AllowDocuments) && tool.Id switch
        {
            Statistics => !profile.Options.Blocked.HasFlag(BlockedTools.Statistics),
            Metadata => !profile.Options.Blocked.HasFlag(BlockedTools.FileDetails),
            Extract => !profile.Options.Blocked.HasFlag(BlockedTools.Extract),
            External => !profile.Options.Blocked.HasFlag(BlockedTools.External),
            _ => false
        };
}
