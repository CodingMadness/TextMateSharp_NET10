using System.Globalization;
using System.Text.Json;

namespace TextMateSharp.Grammars;

/// <summary>
/// Reads VS Code's JSON files leniently: a key that is missing, or on something that is not an
/// object, gives an undefined element instead of an exception.
/// </summary>
internal static class JsonElementExtensions
{
    // VS Code's files hold comments and trailing commas
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Returns an undefined element for blank contents.</summary>
    /// <exception cref="JsonException">The contents are not valid JSON.</exception>
    internal static JsonElement ParseJson(string contents)
    {
        contents = contents.TrimStart('\uFEFF');
        return string.IsNullOrWhiteSpace(contents) ? default : JsonElement.Parse(contents, Options);
    }

    extension(JsonElement element)
    {
        internal bool HasValue => element.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);

        internal bool IsArray => element.ValueKind == JsonValueKind.Array;

        internal bool IsObject => element.ValueKind == JsonValueKind.Object;

        internal JsonElement Get(string key)
        {
            return element.IsObject && element.TryGetProperty(key, out var value) ? value : default;
        }

        /// <summary>The value as text, or null if there is none or it is an object or an array.</summary>
        internal string? Text
        {
            get
            {
                return element.ValueKind switch
                {
                    JsonValueKind.String => element.GetString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Number => element.GetDouble().ToString(CultureInfo.InvariantCulture),
                    _ => null
                };
            }
        }

        internal bool Flag => bool.TryParse(element.Text, out var flag) && flag;
    }
}
