using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Internal.Rules;

internal sealed class RegExpSource
{

    private static readonly Regex HAS_BACK_REFERENCES = new("\\\\(\\d+)");
    private static readonly Regex BACK_REFERENCING_END = new("\\\\(\\d+)");

    private readonly RuleId _ruleId;
    private bool _hasAnchor;
    private readonly bool _hasBackReferences;
    private RegExpSourceAnchorCache _anchorCache;
    private string _source;

    internal RegExpSource(string regExpSource, RuleId ruleId) :
        this(regExpSource, ruleId, true)
    {
    }

    internal RegExpSource(string regExpSource, RuleId ruleId, bool handleAnchors)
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

        _ruleId = ruleId;
        _hasBackReferences = HAS_BACK_REFERENCES.Match(_source).Success;
    }

    internal RegExpSource Clone()
    {
        return new RegExpSource(_source, _ruleId, true);
    }

    internal void SetSource(string newSource)
    {
        if (_source.Equals(newSource))
        {
            return;
        }
        _source = newSource;

        if (_hasAnchor)
        {
            _anchorCache = BuildAnchorCache();
        }
    }

    private void HandleAnchors(string regExpSource)
    {
        if (regExpSource != null)
        {
            int len = regExpSource.Length;
            char ch;
            char nextCh;
            int lastPushedPos = 0;
            StringBuilder output = new StringBuilder();

            bool hasAnchor = false;
            for (int pos = 0; pos < len; pos++)
            {
                ch = regExpSource[pos];

                if (ch == '\\')
                {
                    if (pos + 1 < len)
                    {
                        nextCh = regExpSource[pos + 1];
                        if (nextCh == 'z')
                        {
                            output.Append(regExpSource.SubstringAtIndexes(lastPushedPos, pos));
                            output.Append("$(?!\\n)(?<!\\n)");
                            lastPushedPos = pos + 2;
                        }
                        else if (nextCh == 'A' || nextCh == 'G')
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
                output.Append(regExpSource.SubstringAtIndexes(lastPushedPos, len));
                _source = output.ToString();
            }
        }
        else
        {
            _hasAnchor = false;
            _source = regExpSource;
        }
    }

    internal string ResolveBackReferences(ReadOnlyMemory<char> lineText, OnigCaptureIndex[] captureIndices)
    {
        List<string> capturedValues = new List<string>(captureIndices.Length);

        try
        {
            for (int i = 0; i < captureIndices.Length; i++)
            {
                OnigCaptureIndex captureIndex = captureIndices[i];
                capturedValues.Add(lineText.SubstringAtIndexes(
                    captureIndex.Start,
                    captureIndex.End));
            }

            return BACK_REFERENCING_END.Replace(_source, m =>
            {
                try
                {
                    string value = m.Value;
                    int index = int.Parse(m.Value.SubstringAtIndexes(1, value.Length));
                    return EscapeRegExpCharacters(capturedValues.Count > index ? capturedValues[index] : "");
                }
                catch (Exception)
                {
                    return "";
                }
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }

        return lineText.Span.ToString();
    }

    private static string EscapeRegExpCharacters(string value)
    {
        int valueLen = value.Length;
        var sb = new StringBuilder(valueLen);
        for (int i = 0; i < valueLen; i++)
        {
            char ch = value[i];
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
        return sb.ToString();
    }

    private RegExpSourceAnchorCache BuildAnchorCache()
    {
        string source = _source;
        var sourceLen = source.Length;

        StringBuilder A0_G0_result = new StringBuilder(sourceLen);
        StringBuilder A0_G1_result = new StringBuilder(sourceLen);
        StringBuilder A1_G0_result = new StringBuilder(sourceLen);
        StringBuilder A1_G1_result = new StringBuilder(sourceLen);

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
            A0_G0_result.ToString(),
            A0_G1_result.ToString(),
            A1_G0_result.ToString(),
            A1_G1_result.ToString());
    }

    internal string ResolveAnchors(bool allowA, bool allowG)
    {
        if (!_hasAnchor)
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

    internal string GetSource()
    {
        return _source;
    }

    internal RuleId GetRuleId()
    {
        return _ruleId;
    }

    internal bool HasBackReferences()
    {
        return _hasBackReferences;
    }

}