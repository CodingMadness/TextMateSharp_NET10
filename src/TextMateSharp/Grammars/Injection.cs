global using MatcherPredicate = System.Func<System.Collections.Generic.IList<string>, bool>;

using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Grammars;

/// <summary>
/// -1 | 0 | 1;
/// 0 is the default. -1 for 'L' and 1 for 'R'
/// </summary>
internal enum InjectionPriority
{
    L=-1,
    Default = 0,
    R = 1
}

internal sealed record Injection(InjectionPriority Priority, RuleId? RuleId, IRawGrammar Grammar, MatcherPredicate Matcher)
{
    public bool Match(IList<string> states)
    {
        return Matcher(states);
    }
}
