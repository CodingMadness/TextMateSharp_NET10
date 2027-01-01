using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Rules;

public sealed class BeginEndRule : Rule
{
    public IList<CaptureRule?> BeginCaptures { get; private set; }
    public bool EndHasBackReferences { get; private set; }
    public IList<CaptureRule?> EndCaptures { get; private set; }
    private bool ApplyEndPatternLast { get; }
    internal bool HasMissingPatterns { get; private set; }
    internal IList<RuleId> Patterns { get; }

    private readonly RegExpSource _begin;
    private readonly RegExpSource _end;
    private RegExpSourceList? _cachedCompiledPatterns;

    internal BeginEndRule(RuleId id, ReadOnlyMemory<char> name, ReadOnlyMemory<char> contentName, ReadOnlyMemory<char> begin, IList<CaptureRule?> beginCaptures,
        ReadOnlyMemory<char> end, List<CaptureRule?> endCaptures, bool applyEndPatternLast, CompilePatternsResult patterns)
        : base(id, name, contentName)
    {
        _begin = new RegExpSource(begin, Id);
        _end = new RegExpSource(end, RuleId.END_RULE);

        BeginCaptures = beginCaptures;
        EndHasBackReferences = _end.HasBackReferences();
        EndCaptures = endCaptures;
        ApplyEndPatternLast = applyEndPatternLast;
        Patterns = patterns.Patterns;
        HasMissingPatterns = patterns.HasMissingPatterns;

        _cachedCompiledPatterns = null;
    }

    public ReadOnlyMemory<char> GetEndWithResolvedBackReferences(ReadOnlyMemory<char> lineText, IList<OnigCaptureIndex> captureIndices)
    {
        return _end.ResolveBackReferences(lineText, captureIndices);
    }

    public override void CollectPatternsRecursive(IRuleRegistry grammar, RegExpSourceList sourceList, bool isFirst)
    {
        if (isFirst)
        {
            foreach (var pattern in Patterns)
            {
                var rule = grammar.GetRule(pattern)!;
                rule.CollectPatternsRecursive(grammar, sourceList, false);
            }
        }
        else
        {
            sourceList.Push(_begin);
        }
    }

    public override CompiledRule Compile(IRuleRegistry grammar, ReadOnlyMemory<char>? endRegexSource, bool allowA, bool allowG)
    {
        var precompiled = Precompile(grammar);
        if (_end.HasBackReferences())
        {
            // The end source is only known once a begin match has resolved the back references
            var endSource = endRegexSource ?? throw new ArgumentNullException(nameof(endRegexSource));

            if (ApplyEndPatternLast)
            {
                precompiled.SetSource(precompiled.Length() - 1, endSource);
            }
            else
            {
                precompiled.SetSource(0, endSource);
            }
        }
        return precompiled.Compile(allowA, allowG);
    }

    private RegExpSourceList Precompile(IRuleRegistry grammar)
    {
        if (_cachedCompiledPatterns == null)
        {
            _cachedCompiledPatterns = new RegExpSourceList(grammar);

            CollectPatternsRecursive(grammar, _cachedCompiledPatterns, true);

            if (ApplyEndPatternLast)
            {
                _cachedCompiledPatterns.Push(_end.HasBackReferences() ? _end.Clone() : _end);
            }
            else
            {
                _cachedCompiledPatterns.UnShift(_end.HasBackReferences() ? _end.Clone() : _end);
            }
        }
        return _cachedCompiledPatterns;
    }
}