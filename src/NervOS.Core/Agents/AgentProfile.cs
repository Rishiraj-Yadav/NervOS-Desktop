using NervOS.Core.Writing;

namespace NervOS.Core.Agents;

public sealed record AgentProfile(Guid Id, string Name, string Description, string Instructions,
    Destination Target, bool Enabled, int Version, DateTime CreatedUtc, DateTime UpdatedUtc, bool AllowDocuments = false,
    AgentOptions Options = default, AgentPackage? Package = null, PackageBackup? Previous = null)
{
    public const string BuiltIn = "Writing Assistant";
    public const string Input = "Typed or pasted text";

    public override string ToString() => Enabled ? Name : $"{Name} (disabled)";

    public static string? Validate(string name, string description, string instructions, Destination? target)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80 || name.Any(char.IsControl))
            return "Enter a name of 1 to 80 characters.";
        if (name.Trim().Equals(OrganizerPolicy.Name, StringComparison.OrdinalIgnoreCase) ||
            Enum.GetValues<Template>().Any(t => name.Trim().Equals(t.Describe().Name, StringComparison.OrdinalIgnoreCase)))
            return "Choose a different name from the built-in assistant.";
        if (description.Length > 240) return "Keep the purpose within 240 characters.";
        if (string.IsNullOrWhiteSpace(instructions) || instructions.Length > 4000)
            return "Enter instructions of 1 to 4,000 characters.";
        if (target == null || !target.IsSupported) return "Choose a supported text model.";
        return null;
    }
}
