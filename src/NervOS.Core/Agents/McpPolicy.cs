using System.Globalization;
using System.Text.Json;

namespace NervOS.Core.Agents;

public static class McpPolicy
{
    public static Uri? Endpoint(string address)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Length > 256 ||
            !address.StartsWith("http://127.0.0.1:", StringComparison.Ordinal) ||
            !Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
            uri.Port < 1024 || uri.Host != "127.0.0.1" || uri.UserInfo.Length != 0 ||
            uri.AbsoluteUri != address || uri.AbsolutePath.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('/' or '-' or '_' or '.')))
            return null;
        return uri.Query.Length == 0 && uri.Fragment.Length == 0 ? uri : null;
    }

    public static bool Identifier(string name) => name.Length is > 0 and <= 128 &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    public static bool Plain(string value) => !value.Any(c => char.GetUnicodeCategory(c) == UnicodeCategory.Format ||
        char.IsControl(c) && c is not ('\t' or '\n' or '\r'));
}

public sealed record McpField(string Name, string Type, bool Required, string Description, IReadOnlyList<string> Options)
{
    public string Format => Type switch
    {
        "integer" => "whole number",
        "boolean" => "true or false",
        "string" when Options.Count > 0 => "choose one",
        "string" => "text",
        _ => "number"
    };
    public string Label => $"{Name} · {Format} · {(Required ? "required" : "optional")}";
}

public sealed class McpTool(string name, string description, IReadOnlyList<McpField> fields, string definition)
{
    public string Name => name;
    public string Description => description;
    public IReadOnlyList<McpField> Fields => fields;
    public string Definition => definition;
    public override string ToString() => Name;

    public string Arguments(IReadOnlyDictionary<string, string> values)
    {
        if (values.Keys.Any(k => !Fields.Any(f => f.Name == k))) throw new ArgumentException("Check the selected tool’s fields.");
        var args = new Dictionary<string, object>();
        foreach (var field in Fields)
        {
            if (!values.TryGetValue(field.Name, out var value) || string.IsNullOrWhiteSpace(value))
            {
                if (field.Required) throw new ArgumentException($"Enter a value for {field.Name}.");
                continue;
            }
            if (value.Length > 4000 || !McpPolicy.Plain(value)) throw new ArgumentException($"Use plain text up to 4,000 characters for {field.Name}.");
            if (field.Options.Count > 0 && !field.Options.Contains(value)) throw new ArgumentException($"Choose a listed value for {field.Name}.");
            args[field.Name] = field.Type switch
            {
                "string" => value,
                "integer" when long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
                "number" when decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
                "boolean" when bool.TryParse(value, out var b) => b,
                _ => throw new ArgumentException($"Check {field.Name}. Enter a valid {field.Format}.")
            };
        }
        var json = JsonSerializer.Serialize(args, new JsonSerializerOptions { WriteIndented = true });
        if (json.Length > 16000) throw new ArgumentException("Shorten the inputs before reviewing.");
        return json;
    }
}
