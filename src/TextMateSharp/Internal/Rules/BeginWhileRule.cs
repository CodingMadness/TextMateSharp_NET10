using System;
using System.Collections.Generic;
using TextMateSharp.Helpers;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Rules;

public sealed class BeginWhileRule : Rule
{
    public List<CaptureRule?> BeginCaptures { get; private set; }
    public List<CaptureRule?> WhileCaptures { get; private set; }
    public bool WhileHasBackReferences { get; private set; }
    internal bool HasMissingPatterns { get; private set; }
    internal IList<RuleId> Patterns { get; }
    private StringPool pool;

    private readonly RegExpSource _begin;
    private readonly RegExpSource _while;
    private RegExpSourceList? _cachedCompiledPatterns;
    private RegExpSourceList? _cachedCompiledWhilePatterns;

    internal BeginWhileRule(RuleId id, ReadOnlyMemory<char> name, ReadOnlyMemory<char> contentName, ReadOnlyMemory<char> begin,
        List<CaptureRule?> beginCaptures, ReadOnlyMemory<char> whileStr, List<CaptureRule?> whileCaptures,
        CompilePatternsResult patterns) : base(id, name, contentName)
    {
        _begin = new RegExpSource(begin, Id);
        _while = new RegExpSource(whileStr, RuleId.WHILE_RULE);

        BeginCaptures = beginCaptures;
        WhileCaptures = whileCaptures;
        WhileHasBackReferences = _while.HasBackReferences();
        Patterns = patterns.Patterns;
        HasMissingPatterns = patterns.HasMissingPatterns;

        _cachedCompiledPatterns = null;
        _cachedCompiledWhilePatterns = null;
    }

    public ReadOnlyMemory<char> GetWhileWithResolvedBackReferences(ReadOnlyMemory<char> lineText, IList<OnigCaptureIndex> captureIndices)
    {
        return _while.ResolveBackReferences(lineText, captureIndices);
    }

    public override void CollectPatternsRecursive(IRuleRegistry grammar, RegExpSourceList sourceList, bool isFirst)
    {
        if (isFirst)
        {
            Rule rule;
            foreach (var pattern in Patterns)
            {
                rule = grammar.GetRule(pattern)!;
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
        return Precompile(grammar).Compile(allowA, allowG);
    }

    private RegExpSourceList Precompile(IRuleRegistry grammar)
    {
        if (_cachedCompiledPatterns == null)
        {
            _cachedCompiledPatterns = new RegExpSourceList(grammar);
            CollectPatternsRecursive(grammar, _cachedCompiledPatterns, true);
        }
        return _cachedCompiledPatterns;
    }

    public CompiledRule CompileWhile(ReadOnlyMemory<char>? endRegexSource, bool allowA, bool allowG)
    {
        var precompiled = PrecompileWhile();
        if (_while.HasBackReferences())
        {
            // The while source is only known once a begin match has resolved the back references
            var endSource = endRegexSource ?? throw new ArgumentNullException(nameof(endRegexSource));

            precompiled.SetSource(0, endSource);
        }
        return precompiled.Compile(allowA, allowG);
    }

    private RegExpSourceList PrecompileWhile()
    {
        if (_cachedCompiledWhilePatterns == null)
        {
            _cachedCompiledWhilePatterns = new RegExpSourceList();
            _cachedCompiledWhilePatterns.Push(_while.HasBackReferences() ? _while.Clone() : _while);
        }
        return _cachedCompiledWhilePatterns;
    }

}
