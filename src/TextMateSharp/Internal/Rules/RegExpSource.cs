using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using TextMateSharp.Extensions;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Rules;

internal sealed class RegExpSource
{
    private static readonly Regex HAS_BACK_REFERENCES = new(@"\\(\d+)");
    private static readonly Regex BACK_REFERENCING_END = new(@"\\(\d+)");

    private bool _hasAnchor;
    private readonly bool _hasBackReferences;
    private RegExpSourceAnchorCache? _anchorCache;
    private ReadOnlyMemory<char> _source;

    internal RegExpSource(ReadOnlyMemory<char> regExpSource, RuleId ruleId) :
        this(regExpSource, ruleId, true)
    {

    }

    internal RegExpSource(ReadOnlyMemory<char> regExpSource, RuleId ruleId, bool handleAnchors)
    {
        if (handleAnchors)
        {
            HandleAnchors(regExpSource);
        }
        else
        {
            _source = regExpSource;
            _hasAnchor = false;
        }

        if (_hasAnchor)
        {
            _anchorCache = BuildAnchorCache();
        }

        RuleId = ruleId;
        _hasBackReferences = HAS_BACK_REFERENCES.IsMatch(_source.Span);
    }

    internal RegExpSource Clone()
    {
        return new RegExpSource(_source, RuleId, true);
    }

    private void HandleAnchors(ReadOnlyMemory<char> regExpSource)
    {
        var len = regExpSource.Length;
        var span = regExpSource.Span;

        var lastPushedPos = 0;
        var output = new StringBuilder();

        var hasAnchor = false;

        for (var pos = 0; pos < len; pos++)
        {
            char ch = span[pos];

            if (ch is '\\')
            {
                if (pos + 1 < len)
                {
                    char nextCh = span[pos + 1];

                    if (nextCh is 'z')
                    {
                        output.Append(regExpSource[lastPushedPos..pos]);
                        output.Append(@"$(?!\n)(?<!\n)");
                        lastPushedPos = pos + 2;
                    }
                    else if (nextCh is 'A' or 'G')
                    {
                        hasAnchor = true;
                    }
                    pos++;
                }
            }
        }

        _hasAnchor = hasAnchor;

        if (lastPushedPos == 0)
        {
            // No \z hit
            _source = regExpSource;
        }
        else
        {
            output.Append(regExpSource[lastPushedPos..len]);
            _source = output.ToString().AsMemory();
        }
    }

    internal ReadOnlyMemory<char> ResolveBackReferences(ReadOnlyMemory<char> lineText, IList<OnigCaptureIndex> captureIndices)
    {
        try
        {
            var source = _source.Span;
            var output = new StringBuilder(source.Length);
            var lastPos = 0;

            foreach (var match in BACK_REFERENCING_END.EnumerateMatches(source))
            {
                output.Append(source[lastPos..match.Index]);
                lastPos = match.Index + match.Length;

                // A reference to a group that does not exist is left out
                if (int.TryParse(source[(match.Index + 1)..lastPos], out var index) && index < captureIndices.Count)
                {
                    var capture = captureIndices[index];
                    AppendEscaped(output, lineText.Span[capture.Start..capture.End]);
                }
            }

            return output.Append(source[lastPos..]).ToString().AsMemory();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }

        return lineText;
    }

    private static void AppendEscaped(StringBuilder sb, ReadOnlySpan<char> value)
    {
        var valueLen = value.Length;
        for (var i = 0; i < valueLen; i++)
        {
            var ch = value[i];
            if (char.IsSurrogate(ch))
            {
                if (char.IsHighSurrogate(ch) && i + 1 < valueLen && char.IsLowSurrogate(value[i + 1]))
                {
                    sb.Append(ch).Append(value[++i]);
                }
                else
                {
                    // A lone surrogate is invalid in an Oniguruma pattern, which then fails to compile. vscode-textmate
                    // pastes it too, but vscode-oniguruma converts the pattern and the line to UTF-8, which turns it
                    // into U+FFFD on both sides; match either.
                    sb.Append(@"(?:\p{Cs}|\x{FFFD})");
                }
                continue;
            }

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
    }

    private RegExpSourceAnchorCache BuildAnchorCache()
    {
        var source = _source.Span;
        var sourceLen = source.Length;

        var A0_G0_result = new StringBuilder(sourceLen);
        var A0_G1_result = new StringBuilder(sourceLen);
        var A1_G0_result = new StringBuilder(sourceLen);
        var A1_G1_result = new StringBuilder(sourceLen);

        int pos;
        int len;
        char ch;
        char nextCh;

        for (pos = 0, len = sourceLen; pos < len; pos++)
        {
            ch = source[pos];
            A0_G0_result.Append(ch);
            A0_G1_result.Append(ch);
            A1_G0_result.Append(ch);
            A1_G1_result.Append(ch);

            if (ch == '\\')
            {
                if (pos + 1 < len)
                {
                    nextCh = source[pos + 1];
                    if (nextCh == 'A')
                    {
                        A0_G0_result.Append('\uFFFF');
                        A0_G1_result.Append('\uFFFF');
                        A1_G0_result.Append('A');
                        A1_G1_result.Append('A');
                    }
                    else if (nextCh == 'G')
                    {
                        A0_G0_result.Append('\uFFFF');
                        A0_G1_result.Append('G');
                        A1_G0_result.Append('\uFFFF');
                        A1_G1_result.Append('G');
                    }
                    else
                    {
                        A0_G0_result.Append(nextCh);
                        A0_G1_result.Append(nextCh);
                        A1_G0_result.Append(nextCh);
                        A1_G1_result.Append(nextCh);
                    }
                    pos++;
                }
            }
        }

        return new RegExpSourceAnchorCache(
            A0_G0_result.ToString().AsMemory(),
            A0_G1_result.ToString().AsMemory(),
            A1_G0_result.ToString().AsMemory(),
            A1_G1_result.ToString().AsMemory());
    }

    internal ReadOnlyMemory<char> ResolveAnchors(bool allowA, bool allowG)
    {
        // Built exactly when the source has an anchor
        if (_anchorCache is null)
            return _source;

        if (allowA)
        {
            if (allowG)
                return _anchorCache.A1_G1;

            return _anchorCache.A1_G0;
        }

        if (allowG)
            return _anchorCache.A0_G1;

        return _anchorCache.A0_G0;
    }

    internal bool HasAnchor()
    {
        return _hasAnchor;
    }

    internal ReadOnlyMemory<char> Source
    {
        get => _source;
        set
        {
            if (_source.ContentEquals(value))
            {
                return;
            }
            _source = value;

            if (_hasAnchor)
            {
                _anchorCache = BuildAnchorCache();
            }
        }
    }

    internal RuleId RuleId { get; }

    internal bool HasBackReferences()
    {
        return _hasBackReferences;
    }

}
