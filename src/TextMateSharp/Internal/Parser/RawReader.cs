using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace TextMateSharp.Internal.Parser;

/// <summary>
/// Reads JSON into nested dictionaries, <see cref="List{T}"/>s and plain
/// values: string, bool, int, and float for any other number.
/// </summary>
/// <typeparam name="TMap">The dictionary to create for each object: Raw or ThemeRaw.</typeparam>
internal static class RawReader<TMap> where TMap : Dictionary<string, object?>, new()
{
    // VS Code's files hold comments and trailing commas
    private static readonly JsonReaderOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 256
    };

    /// <exception cref="JsonException">The contents are not valid JSON.</exception>
    public static object? ReadJson(ReadOnlySpan<byte> utf8)
    {
        if (utf8.StartsWith("\uFEFF"u8))
            utf8 = utf8[3..];

        // Text in another encoding still loads, with its invalid bytes replaced
        if (!Utf8.IsValid(utf8))
            utf8 = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(utf8));

        var reader = new Utf8JsonReader(utf8, JsonOptions);
        reader.Read();
        var root = ReadValue(ref reader);
        reader.Read(); // Throws if anything follows the root
        return root;
    }

    private static object? ReadValue(ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                var map = new TMap();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var key = ReadString(ref reader);
                    reader.Read();
                    if (reader.TokenType != JsonTokenType.Null)
                        map[key] = ReadValue(ref reader);
                }
                return map;

            case JsonTokenType.StartArray:
                List<object?> list = [];
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (reader.TokenType != JsonTokenType.Null)
                        list.Add(ReadValue(ref reader));
                }
                return list;

            case JsonTokenType.String:
                return ReadString(ref reader);

            case JsonTokenType.True:
                return true;

            case JsonTokenType.False:
                return false;

            case JsonTokenType.Number:
                if (reader.TryGetInt32(out var integer))
                    return integer;
                return (float)reader.GetDouble();

            default:
                return null;
        }
    }

    private static string ReadString(ref Utf8JsonReader reader)
    {
        try
        {
            return reader.GetString()!;
        }
        catch (InvalidOperationException e)
        {
            // An escape such as \ud800 that is half of a surrogate pair
            throw new JsonException("A string holds an incomplete surrogate pair.", e);
        }
    }
}
