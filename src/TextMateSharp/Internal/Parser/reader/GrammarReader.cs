using System;
using System.IO;
using System.Text;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Parser.reader;

public static class GrammarReader
{
    /// <summary>
    /// Reads a grammarBase in JSON (.tmLanguage.json).
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The contents hold no JSON object at their root, or are an XML property list.
    /// </exception>
    /// <exception cref="System.Text.Json.JsonException">The contents are not valid JSON.</exception>
    public static IRawGrammar ReadGrammarSync(StreamReader reader)
    {
        return Read(Encoding.UTF8.GetBytes(reader.ReadToEnd()));
    }

    /// <summary>
    /// Reads a grammarBase in JSON (.tmLanguage.json) from the stream's position.
    /// The stream is left open.
    /// </summary>
    /// <inheritdoc cref="ReadGrammarSync(StreamReader)" path="/exception"/>
    public static IRawGrammar ReadGrammarSync(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var contents = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);

        // UTF-16 or UTF-32 with its byte order mark: the text reader decodes it
        if (contents is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..] or [0, 0, 0xFE, 0xFF, ..])
        {
            buffer.Position = 0;
            using var reader = new StreamReader(buffer);
            return ReadGrammarSync(reader);
        }

        return Read(contents);
    }

    private static IRawGrammar Read(ReadOnlySpan<byte> utf8)
    {
        if (utf8.StartsWith("\uFEFF"u8))
            utf8 = utf8[3..];
        utf8 = utf8.TrimStart(" \t\r\n"u8);

        if (utf8.StartsWith("<"u8))
        {
            throw new InvalidDataException(
                "XML property list grammars (.tmLanguage, .plist) are not supported. Convert the grammarBase to JSON (.tmLanguage.json).");
        }

        var root = utf8.IsEmpty ? null : RawReader<Raw>.ReadJson(utf8);
        return root as IRawGrammar
            ?? throw new InvalidDataException("The grammarBase holds no JSON object at its root.");
    }
}
