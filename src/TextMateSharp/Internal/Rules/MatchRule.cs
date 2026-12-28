using System.Collections.Generic;

namespace TextMateSharp.Internal.Rules;

public sealed class MatchRule : Rule
{
    public List<CaptureRule?> Captures { get; private set; }

    private readonly RegExpSource _match;
    private RegExpSourceList? _cachedCompiledPatterns;

    internal MatchRule(RuleId id, string? name, string match, List<CaptureRule?> captures) : base(id, name, null)
    {
        _match = new RegExpSource(match, Id);
        Captures = captures;
        _cachedCompiledPatterns = null;
    }

    public override void CollectPatternsRecursive(IRuleRegistry grammar, RegExpSourceList sourceList, bool isFirst)
    {
        sourceList.Push(_match);
    }

    public override CompiledRule Compile(IRuleRegistry grammar, string? endRegexSource, bool allowA, bool allowG)
    {
        if (_cachedCompiledPatterns == null)
        {
            _cachedCompiledPatterns = new RegExpSourceList(grammar);
            CollectPatternsRecursive(grammar, _cachedCompiledPatterns, true);
        }
        return _cachedCompiledPatterns.Compile(allowA, allowG);
    }
}