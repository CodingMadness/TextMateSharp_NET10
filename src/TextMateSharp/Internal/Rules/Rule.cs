using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Internal.Rules;

public abstract class Rule
{
    internal RuleId Id { get; private set; }

    private readonly bool _nameIsCapturing;
    private readonly ReadOnlyMemory<char> _name;
    private readonly bool _contentNameIsCapturing;
    private readonly ReadOnlyMemory<char> _contentName;

    protected Rule(RuleId id, ReadOnlyMemory<char> name, ReadOnlyMemory<char> contentName)
    {
        Id = id;

        _name = name;
        if (!_name.IsEmpty) _nameIsCapturing = RegexSource.HasCaptures(_name);
        _contentName = contentName;
        if (!_contentName.IsEmpty) _contentNameIsCapturing = RegexSource.HasCaptures(_contentName);
    }

    public ReadOnlyMemory<char> GetName(ReadOnlyMemory<char> lineText, IList<OnigCaptureIndex>? captureIndices)
    {
        if (lineText.Span.IsWhiteSpace() || !_nameIsCapturing)
        {
            return _name;
        }

        return RegexSource.ReplaceCaptures(_name, lineText, captureIndices);
    }

    public ReadOnlyMemory<char> GetContentName(ReadOnlyMemory<char> lineText, IList<OnigCaptureIndex>? captureIndices)
    {
        if (_contentName.Span.IsWhiteSpace() || _contentName.IsEmpty || !_contentNameIsCapturing)
        {
            return _contentName;
        }
        return RegexSource.ReplaceCaptures(_contentName, lineText, captureIndices);
    }

    public abstract void CollectPatternsRecursive(IRuleRegistry grammar, RegExpSourceList sourceList, bool isFirst);

    // Null for a rule that has nothing to scan for (CaptureRule)
    public abstract CompiledRule? Compile(IRuleRegistry grammar, string? endRegexSource, bool allowA, bool allowG);
}
