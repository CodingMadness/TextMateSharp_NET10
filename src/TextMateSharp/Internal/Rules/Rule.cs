using System;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Internal.Rules;

public abstract class Rule
{
    internal RuleId Id { get; private set; }

    private readonly bool _nameIsCapturing;
    private readonly string? _name;

    private readonly bool _contentNameIsCapturing;
    private readonly string? _contentName;

    protected Rule(RuleId id, string? name, string? contentName)
    {
        Id = id;

        _name = name;
        if (_name != null) _nameIsCapturing = RegexSource.HasCaptures(_name);
        _contentName = contentName;
        if (_contentName != null) _contentNameIsCapturing = RegexSource.HasCaptures(_contentName);
    }

    public string? GetName(ReadOnlyMemory<char> lineText, ReadOnlySpan<OnigCaptureIndex> captureIndices)
    {
        if (_name is null || !_nameIsCapturing)
        {
            return _name;
        }

        return RegexSource.ReplaceCaptures(_name, lineText, captureIndices);
    }

    public string? GetContentName(ReadOnlyMemory<char> lineText, ReadOnlySpan<OnigCaptureIndex> captureIndices)
    {
        if (_contentName is null || !_contentNameIsCapturing)
        {
            return _contentName;
        }
        return RegexSource.ReplaceCaptures(_contentName, lineText, captureIndices);
    }

    public abstract void CollectPatternsRecursive(IRuleRegistry grammar, RegExpSourceList sourceList, bool isFirst);

    // Null for a rule that has nothing to scan for (CaptureRule)
    public abstract CompiledRule? Compile(IRuleRegistry grammar, string? endRegexSource, bool allowA, bool allowG);
}
