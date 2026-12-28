using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Utils;

public static class RegexSource
{

    private static readonly Regex CAPTURING_REGEX_SOURCE = new(
        @"\$(\d+)|\$\{(\d+):\/(downcase|upcase)}");

    public static string EscapeRegExpCharacters(string value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));

        var valueLen = value.Length;
        if (valueLen == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(valueLen);
        for (var i = 0; i < valueLen; i++)
        {
            var ch = value[i];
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
        return sb.ToString();
    }

    public static bool HasCaptures([NotNullWhen(true)] string? regexSource)
    {
        if (regexSource == null)
        {
            return false;
        }
        return CAPTURING_REGEX_SOURCE.IsMatch(regexSource);
    }

    public static string ReplaceCaptures(string regexSource, ReadOnlyMemory<char> captureSource, OnigCaptureIndex[]? captureIndices)
    {
        return CAPTURING_REGEX_SOURCE.Replace(
            regexSource, m => GetReplacement(m.Value, captureSource, captureIndices));
    }

    private static string GetReplacement(string match, ReadOnlyMemory<char> captureSource, OnigCaptureIndex[]? captureIndices)
    {
        var matchSpan = match.AsSpan();
        var doublePointIndex = matchSpan.IndexOf(':');

        var index = ParseCaptureIndex(matchSpan, doublePointIndex);

        ReadOnlySpan<char> commandSpan = default;
        if (doublePointIndex != -1)
        {
            var commandStart = doublePointIndex + 2;
            var commandLength = matchSpan.Length - commandStart - 1; // exclude trailing '}'
            if (commandLength > 0)
            {
                commandSpan = matchSpan.Slice(commandStart, commandLength);
            }
        }

        var capture = captureIndices != null && captureIndices.Length > index ? captureIndices[index] : default;
        if (capture.IsDefined)
        {
            var result = captureSource.SubstringAtIndexes(capture.Start, capture.End);

            // Remove leading dots that would make the selector invalid
            var start = 0;
            while (start < result.Length && result[start] == '.')
            {
                start++;
            }
            if (start != 0)
            {
                result = result.Substring(start);
            }
            if (commandSpan.SequenceEqual("downcase".AsSpan()))
            {
                return result.ToLower();
            }

            if (commandSpan.SequenceEqual("upcase".AsSpan()))
            {
                return result.ToUpper();
            }

            return result;
        }

        return match;
    }

    private static int ParseCaptureIndex(ReadOnlySpan<char> matchSpan, int doublePointIndex)
    {
        var start = doublePointIndex != -1 ? 2 : 1;
        var end = doublePointIndex != -1 ? doublePointIndex : matchSpan.Length;

        var value = 0;
        for (var i = start; i < end; i++)
        {
            value = value * 10 + (matchSpan[i] - '0');
        }

        return value;
    }
}