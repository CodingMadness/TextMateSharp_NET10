using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DotNext.Buffers;
using TextMateSharp.Extensions;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Utils;

public static partial class RegexSource
{
    private static readonly Regex CAPTURING_REGEX_SOURCE = CAPTURING_MATCHER();

    public static StringBuilder EscapeRegExpCharacters(ReadOnlyMemory<char> value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentNullException(nameof(value));

        var valueLen = value.Length;

        if (valueLen == 0)
        {
            return new();
        }

        var sb = new StringBuilder(valueLen);
        var span = value.Span;

        for (var i = 0; i < valueLen; i++)
        {
            var ch = span[i];

            switch (ch)
            {
                case '-':
                case '\\':
                case '{':
                case '}':
                case '*':
                case '+':
                case '?':
                case '|':
                case '^':
                case '$':
                case '.':
                case ',':
                case '[':
                case ']':
                case '(':
                case ')':
                case '#':
                    /* escaping white space chars is actually not necessary:
                    case ' ':
                    case '\t':
                    case '\n':
                    case '\f':
                    case '\r':
                    case 0x0B: // vertical tab \v
                    */
                    sb.Append('\\');
                    break;
            }
            sb.Append(ch);
        }
        return sb;
    }

    public static bool HasCaptures(ReadOnlyMemory<char> regexSource)
    {
        if (regexSource.IsEmpty)
        {
            return false;
        }
        return CAPTURING_REGEX_SOURCE.IsMatch(regexSource.Span);
    }

    public static ReadOnlyMemory<char> ReplaceCaptures(ReadOnlyMemory<char> regexSource, ReadOnlyMemory<char> captureSource, IList<OnigCaptureIndex>? captureIndices)
    {
        var output = new StringBuilder(regexSource.Length);
        var lastPos = 0;

        foreach (var match in CAPTURING_REGEX_SOURCE.EnumerateMatches(regexSource.Span))
        {
            output.Append(regexSource[lastPos..match.Index]);
            output.Append(GetReplacement(regexSource.Slice(match.Index, match.Length), captureSource, captureIndices));
            lastPos = match.Index + match.Length;
        }

        return output.Append(regexSource[lastPos..]).ToString().AsMemory();
    }

    private static ReadOnlySpan<char> GetReplacement(ReadOnlyMemory<char> match, ReadOnlyMemory<char> captureSource, IList<OnigCaptureIndex>? captureIndices)
    {
        var matchSpan = match.Span;
        var doublePointIndex = matchSpan.IndexOf(':');
        var index = ParseCaptureIndex(match, doublePointIndex);
        ReadOnlySpan<char> commandSpan = [];

        if (doublePointIndex != -1)
        {
            var commandStart = doublePointIndex + 2;
            var commandLength = matchSpan.Length - commandStart - 1; // exclude trailing '}'

            if (commandLength > 0)
            {
                commandSpan = matchSpan.Slice(commandStart, commandLength);
            }
        }

        var capture = captureIndices != null && captureIndices.Count > index ? captureIndices[index] : default;

        if (capture.IsDefined)
        {
            // Remove leading dots that would make the selector invalid
            var result = captureSource[capture.Start..capture.End].TrimStart('.');


            const int stackallocThreshold = 256;
            using SpanOwner<char> buffer = result.Length <= stackallocThreshold
                ? new(stackalloc char[stackallocThreshold], result.Length)
                : new(result.Length);

            switch (commandSpan)
            {
                case "downcase":
                    _ = result.Span.ToLower(buffer.Span, CultureInfo.CurrentCulture);
                    break;
                case "upcase":
                    _ = result.Span.ToUpper(buffer.Span, CultureInfo.CurrentCulture);
                    break;
            }

            return result.Span;
        }

        return match.Span;
    }

    private static int ParseCaptureIndex(ReadOnlyMemory<char> matchAsMemory, int doublePointIndex)
    {
        var start = doublePointIndex != -1 ? 2 : 1;
        var end = doublePointIndex != -1 ? doublePointIndex : matchAsMemory.Length;

        int value = 0;
        var span = matchAsMemory.Span;

        for (int i = start; i < end; i++)
        {
            value = value * 10 + (span[i] - '0');
        }

        return value;
    }

    [GeneratedRegex(@"\$(\d+)|\$\{(\d+):\/(downcase|upcase)}")]
    private static partial Regex CAPTURING_MATCHER();
}
