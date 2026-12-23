using System.Text.Json;
using NervOS.Core.Agents;

namespace NervOS.Infrastructure.Providers;

internal static class McpSchema
{
    private static string Text(JsonElement item, string key) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    public static McpTool? Read(JsonElement item, string name)
    {
        var description = Text(item, "description");
        if (!McpPolicy.Identifier(name) || description.Length > 1200 || !McpPolicy.Plain(description) ||
            !item.TryGetProperty("inputSchema", out var schema) || Text(schema, "type") != "object" ||
            schema.EnumerateObject().Any(p => p.Name is not ("type" or "properties" or "required" or "title" or "description" or "additionalProperties" or "$schema")))
            return null;
        var fields = new List<McpField>();
        var required = new HashSet<string>();
        if (schema.TryGetProperty("required", out var list))
            foreach (var field in list.EnumerateArray()) required.Add(field.GetString() ?? "");
        if (schema.TryGetProperty("properties", out var properties))
        {
            foreach (var property in properties.EnumerateObject())
            {
                var field = property.Value;
                var type = Text(field, "type");
                var hint = Text(field, "description");
                if (!McpPolicy.Identifier(property.Name) || type is not ("string" or "number" or "integer" or "boolean") ||
                    fields.Count >= 16 || hint.Length > 400 || !McpPolicy.Plain(hint) ||
                    field.EnumerateObject().Any(p => p.Name is not ("type" or "title" or "description" or "enum" or "default"))) return null;
                var options = new List<string>();
                if (type == "boolean") options.AddRange(["true", "false"]);
                if (field.TryGetProperty("enum", out var choices))
                {
                    if (type != "string" || choices.GetArrayLength() is 0 or > 40) return null;
                    foreach (var option in choices.EnumerateArray())
                    {
                        if (option.ValueKind != JsonValueKind.String || option.GetString() is not { Length: > 0 and <= 128 } value ||
                            !McpPolicy.Plain(value) || value.Any(char.IsControl)) return null;
                        options.Add(value);
                    }
                }
                fields.Add(new(property.Name, type, required.Remove(property.Name), hint, options.AsReadOnly()));
            }
        }
        return required.Count == 0 ? new(name, description, fields.AsReadOnly(), item.GetRawText()) : null;
    }
}
