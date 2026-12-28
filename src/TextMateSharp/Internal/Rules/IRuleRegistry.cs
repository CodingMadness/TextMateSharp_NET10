using System;

namespace TextMateSharp.Internal.Rules;

public interface IRuleRegistry
{
    // Null while the rule is still being compiled: a rule can include itself
    Rule? GetRule(RuleId patternId);

    Rule RegisterRule(Func<RuleId, Rule> factory);
}