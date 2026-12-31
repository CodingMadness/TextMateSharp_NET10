using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Matcher;

internal static class Matcher
{
    internal static IList<PriorityBasedMatcher<IList<string>>> CreateMatchers(ReadOnlyMemory<char> selector)
    {
        return CreateMatchers(selector, NameMatcher.Default);
    }

    internal static IList<PriorityBasedMatcher<IList<string>>> CreateMatchers(ReadOnlyMemory<char> selector, IMatchesName<IList<ReadOnlyMemory<char>>> matchesName)
    {
        return new MatcherBuilder<IList<ReadOnlyMemory<char>>>(selector, matchesName).Results;
    }
}
