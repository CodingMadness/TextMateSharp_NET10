using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Matcher;

internal static class Matcher
{
    internal static IList<PriorityBasedMatcher<StringList>> CreateMatchers(ReadOnlyMemory<char> selector)
    {
        return CreateMatchers(selector, NameMatcher.Default);
    }

    internal static IList<PriorityBasedMatcher<StringList>> CreateMatchers(ReadOnlyMemory<char> selector,
                                                                                            IMatchesName<StringList> matchesName)
    {
        return new MatcherBuilder<StringList>(selector, matchesName).Results;
    }
}
