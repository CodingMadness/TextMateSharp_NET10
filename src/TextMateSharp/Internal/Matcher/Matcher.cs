using System.Collections.Generic;

namespace TextMateSharp.Internal.Matcher;

internal static class Matcher
{
    internal static IList<PriorityBasedMatcher<IList<string>>> CreateMatchers(string selector)
    {
        return CreateMatchers(selector, NameMatcher.Default);
    }

    internal static IList<PriorityBasedMatcher<IList<string>>> CreateMatchers(string selector, IMatchesName<IList<string>> matchesName)
    {
        return new MatcherBuilder<IList<string>>(selector, matchesName).Results;
    }
}
