using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DotNext;
using DotNext.Buffers;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Utils;

public static partial class RegexSource
{
    private static readonly Regex CAPTURING_REGEX_SOURCE = CAPTURING_MATCHER();

    public static ReadOnlyMemory<char> EscapeRegExpCharacters(ReadOnlyMemory<char> value)
    {
        if (value.IsEmpty)
            throw new ArgumentNullException(nameof(value));

        var valueLen = value.Length;
        
        if (valueLen == 0)
        {
            return "".AsMemory();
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
        return sb.ToString().AsMemory();
    }

    public static bool HasCaptures([NotNullWhen(true)] ReadOnlyMemory<char> regexSource)
    {
        if (regexSource.IsEmpty)
        {
            return false;
        }
        return CAPTURING_REGEX_SOURCE.IsMatch(regexSource);
    }

    public static ReadOnlyMemory<char> ReplaceCaptures(ReadOnlyMemory<char> regexSource, ReadOnlyMemory<char> captureSource, IList<OnigCaptureIndex>? captureIndices)
    {
        return CAPTURING_REGEX_SOURCE.Replace(regexSource, m => GetReplacement(m.Value, captureSource, captureIndices));
    }

    private static ReadOnlyMemory<char> GetReplacement(ReadOnlyMemory<char> match, ReadOnlyMemory<char> captureSource, IList<OnigCaptureIndex>? captureIndices)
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
        // Remove leading dots that would make the selector invalid
        var captureSpan = captureSource.Span;
        
        if (capture.IsDefined)
        {
            var result = captureSpan.Slice(capture.Start, capture.End - capture.Start);
            int start = 0;
            
            while (start < result.Length && result[start] == '.')
            {
                start++;
            }
            if (start != 0)
            {
                result = result[start..];
            }

            const int stackallocThreshold = 256;
            using SpanOwner<char> result2Lower = result.Length <= stackallocThreshold
                ? new(stackalloc char[stackallocThreshold], result.Length)
                : new(result.Length);
            
            if(commandSpan.BitwiseEquals("downcase".AsSpan()))
            {
                result.ToLower(result2Lower.Span, CultureInfo.CurrentCulture);
            }

            if (commandSpan.BitwiseEquals("upcase".AsSpan()))
            {
                result.ToLower(result2Lower.Span, CultureInfo.CurrentCulture);
            }

            return result2Lower.Span.ToString().AsMemory();
        }

        return match;
    }

    private static int ParseCaptureIndex(ReadOnlyMemory<char> matchAsMemory, int doublePointIndex)
    {
        var start = doublePointIndex != -1 ? 2 : 1;
        var end = doublePointIndex != -1 ? doublePointIndex : matchAsMemory.Length;

        int value = 0;
        var span = matchAsMemory.Span;
        
        for (int i = start; i < end; i++)
        {
            value *= 10 + (span[i] - '0');
        }

        return value;
    }

    [GeneratedRegex(@"\$(\d+)|\$\{(\d+):\/(downcase|upcase)}")]
    private static partial Regex CAPTURING_MATCHER();
}