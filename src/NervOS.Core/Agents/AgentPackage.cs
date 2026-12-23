using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NervOS.Core.Agents;

public sealed class PackageException(string message) : Exception(message);

/// <summary>Immutable, data-only defaults. An instance can further restrict these capabilities.</summary>
public sealed record AgentPackage(string Publisher, Guid Id, string Version, string Name, string Purpose,
    string Instructions, bool Documents, BlockedTools Available)
{
    public const int MaxBytes = 32768;
    public const BlockedTools AllTools = BlockedTools.Statistics | BlockedTools.FileDetails | BlockedTools.Extract | BlockedTools.External;
    private const string Invalid = "Choose a valid .nervos v1 text file. Archives, extra fields and duplicate fields are not supported.";
    private sealed record Manifest(int Schema, string Publisher, string Id, string Version, string Name,
        string Purpose, string Instructions, string[] Requires, string[] Optional);
    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 4,
        WriteIndented = true
    };
    private static readonly (BlockedTools Flag, string Id)[] Tools =
    [
        (BlockedTools.Statistics, ToolRegistry.Statistics), (BlockedTools.FileDetails, ToolRegistry.Metadata),
        (BlockedTools.Extract, ToolRegistry.Extract), (BlockedTools.External, ToolRegistry.External)
    ];

    internal IEnumerable<string> Capabilities => Optional();

    private IEnumerable<string> Optional()
    {
        if (Documents) yield return "documents";
        foreach (var item in Tools)
            if (Available.HasFlag(item.Flag)) yield return item.Id;
    }

    public string Source => $"{Publisher}  ·  v{Version}  ·  Unverified publisher";
    public string Requests => string.Join("  ·  ", Optional().Select(id => ToolRegistry.Find(id)?.Name ?? "PDF or TXT input")
        .DefaultIfEmpty("None"));
    public override string ToString() => Id.ToString();

    public void Validate()
    {
        if (Id == Guid.Empty || !CompanionInfo.ValidName(Publisher) || Version.Length > 20 ||
            !Regex.IsMatch(Version, @"\A(?:0|[1-9][0-9]{0,5})(?:\.(?:0|[1-9][0-9]{0,5})){2}\z"))
            throw new PackageException("The package needs a publisher, a unique ID and a version like 1.0.0.");
        if (Name != Name.Trim() || !CompanionInfo.ValidText(Name, 80) || Name.Any(char.IsControl) ||
            (Purpose.Length > 0 && (!CompanionInfo.ValidText(Purpose, 240) || Purpose.Any(char.IsControl))) ||
            !CompanionInfo.ValidText(Instructions, 4000))
            throw new PackageException("Check the name, purpose and instructions. Use plain text without hidden formatting.");
        if ((Available & ~AllTools) != 0 || (!Documents && (Available & (BlockedTools.FileDetails | BlockedTools.Extract)) != 0))
            throw new PackageException("File tools require the optional documents capability.");
    }

    public bool Permits(bool documents, AgentOptions options) =>
        (!documents || Documents) && (options.Blocked | Available) == AllTools;

    public byte[] Encode()
    {
        Validate();
        var data = JsonSerializer.SerializeToUtf8Bytes(new Manifest(1, Publisher, Id.ToString(), Version, Name,
            Purpose, Instructions, ["text"], Optional().ToArray()), Format);
        if (data.Length > MaxBytes) throw new PackageException("Keep the package within 32 KiB.");
        return data;
    }

    public static AgentPackage Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > MaxBytes) throw new PackageException("Choose a nonempty .nervos file up to 32 KiB.");
        if (bytes.StartsWith(System.Text.Encoding.UTF8.Preamble)) bytes = bytes[3..];
        Manifest data;
        try { data = JsonSerializer.Deserialize<Manifest>(bytes, Format) ?? throw new PackageException(Invalid); }
        catch (JsonException) { throw new PackageException(Invalid); }
        if (data.Schema != 1) throw new PackageException("Unsupported package version. Ask for the NervOS v1 format.");
        if (!Guid.TryParseExact(data.Id, "D", out var id)) throw new PackageException(Invalid);
        if (data.Requires is not ["text"] || data.Optional.Length > 5 ||
            data.Optional.Distinct().Count() != data.Optional.Length)
            throw new PackageException("Only reviewed text can be required. Check for duplicate or unsupported capabilities.");
        var available = BlockedTools.None;
        foreach (var capability in data.Optional)
        {
            if (capability == "documents") continue;
            var flag = Tools.FirstOrDefault(t => t.Id == capability).Flag;
            if (flag == BlockedTools.None) throw new PackageException("This package requests an unsupported tool.");
            available |= flag;
        }
        var package = new AgentPackage(data.Publisher, id, data.Version, data.Name, data.Purpose,
            data.Instructions, data.Optional.Contains("documents"), available);
        package.Validate();
        return package;
    }

    public static AgentPackage FromProfile(AgentProfile profile)
    {
        var available = AllTools & ~profile.Options.Blocked;
        if (!profile.AllowDocuments) available &= ~(BlockedTools.FileDetails | BlockedTools.Extract);
        return new("Local author", Guid.NewGuid(), "1.0.0", profile.Name, profile.Description, profile.Instructions,
            profile.AllowDocuments, available);
    }

    public static AgentPackage ForSharing(AgentProfile profile, string publisher, string name, string purpose, string instructions)
    {
        var package = FromProfile(profile) with
        {
            Publisher = publisher.Trim(),
            Name = name.Trim(),
            Purpose = purpose.Trim(),
            Instructions = instructions
        };
        package.Validate();
        package.CheckForPrivateText();
        return package;
    }

    public void CheckForPrivateText()
    {
        // No runtime state is serialized. Also catch common secrets pasted into otherwise shareable prose.
        foreach (var text in new[] { Publisher, Name, Purpose, Instructions })
            if (Regex.IsMatch(text, @"(?i)(?:[a-z]:[\\/]|\\\\|file:|nervos(?:-api)?://|(?:^|\s)/(?:[^/\s]+/)+|sk-[\w-]{6,}|AIza[\w-]{8,}|[a-z0-9_-]{36,}|gh[pousr]_|github_pat_|bearer\s+|(?:password|token|secret|api[ _-]?key)\s*[:=]|-----BEGIN [^\r\n]*PRIVATE KEY)", RegexOptions.NonBacktracking))
                throw new PackageException("Remove possible keys, private addresses and file paths before sharing.");
    }
}
