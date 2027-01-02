using System;
namespace TextMateSharp.Internal.Rules;

public sealed class CaptureRule : Rule
{
    public RuleId? RetokenizeCapturedWithRuleId { get; private set; }

    internal CaptureRule(RuleId id, ReadOnlyMemory<char> name, ReadOnlyMemory<char> contentName, RuleId? retokenizeCapturedWithRuleId) 
    : base(id, name, contentName)
    {
        RetokenizeCapturedWithRuleId = retokenizeCapturedWithRuleId;
    }

    public override void CollectPatternsRecursive(IRuleRegistry grammar, RegExpSourceList sourceList, bool isFirst)
    {

    }

    public override CompiledRule? Compile(IRuleRegistry grammar, ReadOnlyMemory<char>? endRegexSource, bool allowA, bool allowG)
    {
        return null;
    }

}
