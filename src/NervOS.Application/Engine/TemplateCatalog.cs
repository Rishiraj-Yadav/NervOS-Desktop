using NervOS.Core.Agents;

namespace NervOS.Application.Engine;

public sealed record CatalogItem(string Category, AgentPackage Package, bool Bundled);

public static class TemplateCatalog
{
    private static CatalogItem Load(string file, string category)
    {
        using var stream = typeof(TemplateCatalog).Assembly.GetManifestResourceStream($"Catalog.{file}.nervos")
            ?? throw new InvalidOperationException("Bundled template is missing.");
        if (stream.Length > AgentPackage.MaxBytes) throw new PackageException("Bundled template is too large.");
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return new(category, AgentPackage.Decode(data), true);
    }

    public static IReadOnlyList<CatalogItem> Bundled { get; } = Array.AsReadOnly<CatalogItem>([
        Load("reading", "Study"), Load("reply", "Writing"), Load("meeting", "Work"),
        Load("plain", "Writing"), Load("quiz", "Study"), Load("plan", "Work")
    ]);
}
