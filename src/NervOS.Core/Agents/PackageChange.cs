namespace NervOS.Core.Agents;

public sealed record PackageBackup(AgentPackage Package, string Purpose, string Instructions);

public sealed class PackageChange
{
    public AgentProfile Original { get; }
    public AgentPackage Candidate { get; }
    public bool Rollback { get; }

    public PackageChange(AgentProfile original, AgentPackage candidate, bool rollback)
    {
        Original = original;
        Candidate = candidate;
        Rollback = rollback;
        Validate();
    }

    public static bool SameFamily(AgentPackage a, AgentPackage b) =>
        a.Id == b.Id && a.Publisher.Equals(b.Publisher, StringComparison.OrdinalIgnoreCase);

    public static bool Newer(AgentPackage candidate, AgentPackage installed) =>
        SameFamily(candidate, installed) && Version.Parse(candidate.Version) > Version.Parse(installed.Version);

    public void Validate()
    {
        Candidate.Validate();
        if (Original.Package is not { } current || !SameFamily(Candidate, current))
            throw new PackageException("Choose a package with the same ID and publisher as this agent.");
        if (Rollback ? Original.Previous?.Package != Candidate : !Newer(Candidate, current))
            throw new PackageException(Rollback ? "The previous version is unavailable." : "Choose a newer version of this package.");
    }

    public string Purpose => Rollback ? Original.Previous!.Purpose :
        Original.Description == Original.Package!.Purpose ? Candidate.Purpose : Original.Description;
    public bool CustomPrompt => Original.Instructions != Original.Package!.Instructions;
    public string Instructions => Rollback ? Original.Previous!.Instructions :
        CustomPrompt ? Original.Instructions : Candidate.Instructions;
    public bool Documents => Original.AllowDocuments && Candidate.Documents;
    public AgentOptions Options => Original.Options with
    {
        Blocked = Original.Options.Blocked | (AgentPackage.AllTools & ~Candidate.Available)
    };

    private static string Difference(AgentPackage a, AgentPackage b)
    {
        var names = a.Capabilities.Except(b.Capabilities).Select(id => ToolRegistry.Find(id)?.Name ?? "PDF or TXT input");
        return string.Join(", ", names.DefaultIfEmpty("None"));
    }

    public string Added => Difference(Candidate, Original.Package!);
    public string Removed => Difference(Original.Package!, Candidate);
}
