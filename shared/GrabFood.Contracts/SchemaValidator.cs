using System.Text.Json;
using System.Text.RegularExpressions;

namespace GrabFood.Contracts;

// Interpreter for the deliberately small draft-07 subset used by the checked-in contract.
// The same schema is validated with AJV in TypeScript and exercised cross-language in tests.
public static class SchemaValidator
{
    public static readonly JsonElement Schema = JsonDocument
        .Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "contracts/event.schema.json"))
        )
        .RootElement.Clone();

    public static bool Valid(JsonElement value, JsonElement schema)
    {
        if (schema.TryGetProperty("oneOf", out var choices))
            return choices.EnumerateArray().Count(s => Valid(value, s)) == 1;
        if (
            schema.TryGetProperty("const", out var constant)
            && value.GetRawText() != constant.GetRawText()
        )
            return false;
        if (
            schema.TryGetProperty("enum", out var variants)
            && !variants.EnumerateArray().Any(v => v.GetRawText() == value.GetRawText())
        )
            return false;
        if (schema.TryGetProperty("type", out var type))
        {
            bool Match(string? t) =>
                t switch
                {
                    "null" => value.ValueKind == JsonValueKind.Null,
                    "string" => value.ValueKind == JsonValueKind.String,
                    "integer" => value.TryGetInt64Safe(),
                    "object" => value.ValueKind == JsonValueKind.Object,
                    "array" => value.ValueKind == JsonValueKind.Array,
                    _ => false,
                };
            if (
                !(
                    type.ValueKind == JsonValueKind.Array
                        ? type.EnumerateArray().Any(t => Match(t.GetString()))
                        : Match(type.GetString())
                )
            )
                return false;
        }
        if (
            value.ValueKind == JsonValueKind.Object
            && schema.TryGetProperty("properties", out var props)
        )
        {
            if (
                schema
                    .GetProperty("required")
                    .EnumerateArray()
                    .Any(k => !value.TryGetProperty(k.GetString()!, out _))
            )
                return false;
            foreach (var p in value.EnumerateObject())
                if (
                    !props.TryGetProperty(p.Name, out var definition) || !Valid(p.Value, definition)
                )
                    return false;
        }
        if (value.ValueKind == JsonValueKind.Array)
        {
            if (
                schema.TryGetProperty("minItems", out var min)
                && value.GetArrayLength() < min.GetInt32()
            )
                return false;
            if (
                schema.TryGetProperty("maxItems", out var max)
                && value.GetArrayLength() > max.GetInt32()
            )
                return false;
            if (
                schema.TryGetProperty("items", out var item)
                && value.EnumerateArray().Any(v => !Valid(v, item))
            )
                return false;
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            var s = value.GetString()!;
            if (schema.TryGetProperty("minLength", out var min) && s.Length < min.GetInt32())
                return false;
            if (schema.TryGetProperty("maxLength", out var max) && s.Length > max.GetInt32())
                return false;
            if (
                schema.TryGetProperty("pattern", out var pattern)
                && !Regex.IsMatch(s, pattern.GetString()!)
            )
                return false;
            if (
                schema.TryGetProperty("format", out _)
                && (!s.EndsWith('Z') && !s.EndsWith("+00:00") || !DateTimeOffset.TryParse(s, out _))
            )
                return false;
        }
        if (value.ValueKind == JsonValueKind.Number)
        {
            if (
                schema.TryGetProperty("minimum", out var min)
                && value.GetDecimal() < min.GetDecimal()
            )
                return false;
            if (
                schema.TryGetProperty("maximum", out var max)
                && value.GetDecimal() > max.GetDecimal()
            )
                return false;
        }
        return true;
    }

    static bool TryGetInt64Safe(this JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _);
}
