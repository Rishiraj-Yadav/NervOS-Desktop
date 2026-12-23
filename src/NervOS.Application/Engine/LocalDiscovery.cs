using NervOS.Core.Agents;

namespace NervOS.Application.Engine;

public interface ILocalRegistrations
{
    IEnumerable<string> ReadSlots();
}

public sealed record LocalListing(string Name, CompanionAddress Address)
{
    public string Identity => $"Port {Address.Port}  ·  Identity ending {Address.Fingerprint[^12..]}";
    public string Paste => $"nervos://127.0.0.1:{Address.Port}/{Address.Fingerprint}";
}

public static class LocalDiscovery
{
    public static IReadOnlyList<LocalListing> Refresh(ILocalRegistrations? source, bool localOnly)
    {
        if (source == null || localOnly) return [];
        var rows = new List<LocalListing>();
        foreach (var message in source.ReadSlots().Take(16))
        {
            if (message.Length > 160) continue;
            var parts = message.Split('|');
            if (parts.Length != 3 || parts[0] != "1" || !CompanionInfo.ValidName(parts[1]) ||
                CompanionAddress.Parse(parts[2]) is not { } address) continue;
            rows.Add(new(parts[1], address));
        }
        return rows.Where(r => rows.Count(other => other.Address.Port == r.Address.Port ||
            other.Address.Key == r.Address.Key) == 1).OrderBy(r => r.Name).ToArray();
    }
}
