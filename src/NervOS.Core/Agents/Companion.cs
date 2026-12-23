using System.Security.Cryptography;
using System.Text;

namespace NervOS.Core.Agents;

public sealed record CompanionAddress(int Port, string Fingerprint)
{
    public static CompanionAddress? Parse(string input)
    {
        const string prefix = "nervos://127.0.0.1:";
        if (input.Length > 90 || !input.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var parts = input[prefix.Length..].Split('/');
        if (parts.Length != 2 || parts[0].Length is < 4 or > 5 || parts[0][0] == '0' ||
            !parts[0].All(char.IsAsciiDigit) || !int.TryParse(parts[0], out var port) || port is < 1024 or > 65535 ||
            parts[1].Length != 64 || !parts[1].All(char.IsAsciiHexDigit)) return null;
        return new(port, parts[1].ToUpperInvariant());
    }

    // Remote addresses are never accepted by local discovery or local pairing.
    public string? RemoteHost { get; private init; }
    public bool Remote => RemoteHost != null;
    public string Identity => Remote ? "remote:" + Convert.ToHexString(SHA256.HashData(
        Encoding.ASCII.GetBytes($"nervos+tls://{RemoteHost}:{Port}/{Fingerprint}"))) : Fingerprint;
    public string Key => "connected:" + Identity;

    public static CompanionAddress? ParseRemote(string input)
    {
        const string prefix = "nervos+tls://";
        if (input.Length > 100 || !input.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var parts = input[prefix.Length..].Split(":443/", StringSplitOptions.None);
        if (parts.Length != 2 || parts[1].Length != 64 || !parts[1].All(char.IsAsciiHexDigit) ||
            !PublicAddress(parts[0])) return null;
        return new(443, parts[1].ToUpperInvariant()) { RemoteHost = parts[0] };
    }

    // Only canonical IPv4 literals. Exclude special-use networks including documentation ranges.
    private static bool PublicAddress(string host)
    {
        var parts = host.Split('.');
        if (parts.Length != 4) return false;
        Span<byte> octets = stackalloc byte[4];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Length is < 1 or > 3 || part.Length > 1 && part[0] == '0' ||
                !part.All(char.IsAsciiDigit) || !byte.TryParse(part, out octets[i])) return false;
        }
        return IsPublic(octets);
    }

    private static bool IsPublic(ReadOnlySpan<byte> ip) => ip switch
    {
        [0 or 10 or 127 or >= 224, _, _, _] => false,
        [100, >= 64 and <= 127, _, _] or [169, 254, _, _] or [172, >= 16 and <= 31, _, _] => false,
        [192, 168, _, _] or [192, 0, 0 or 2, _] or [192, 31, 196, _] or [192, 52, 193, _] => false,
        [192, 88, 99, _] or [192, 175, 48, _] or [198, 18 or 19, _, _] => false,
        [198, 51, 100, _] or [203, 0, 113, _] => false,
        [_, _, _, _] => true,
        _ => false
    };
}

public sealed record CompanionInfo(CompanionAddress Address, Guid Session, string Name, bool SupportsCancel = false)
{
    public string DisplayName => Address.Remote ? $"Remote · {Name}" : Name;
    public static readonly TimeSpan RemoteLifetime = TimeSpan.FromMinutes(10);
    public bool AcceptsCode(string code) => Address.Remote
        ? code.Length == 64 && code.All(char.IsAsciiHexDigit) && !code.Equals(Address.Fingerprint, StringComparison.OrdinalIgnoreCase)
        : code.Length == 8 && code.All(char.IsAsciiDigit);
    public const string Scope = "text.progress.result";
    public const string CancelScope = Scope + ".cancel";
    public string Capabilities => SupportsCancel ? CancelScope : Scope;
    public static bool ValidName(string value) => value.Length is > 0 and <= 64 && value == value.Trim() &&
        value.All(ch => char.IsLetterOrDigit(ch) || " -_.".Contains(ch)) && value.Any(char.IsLetterOrDigit);
    public static bool ValidText(string value, int max) => value.Length <= max && !string.IsNullOrWhiteSpace(value) &&
        !value.Any(ch => (char.IsControl(ch) && ch is not ('\r' or '\n' or '\t')) ||
            char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.Format);
}

public sealed record CompanionReview(Guid Id, CompanionInfo App, string Text)
{
    public override string ToString() => Id.ToString();
}
