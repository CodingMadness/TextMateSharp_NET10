using System;
using System.Collections.Generic;
using System.Linq;
using DotNext.Buffers;

namespace TextMateSharp.Internal.Grammars;

public sealed class BalancedBracketSelectors(List<string> balancedBracketScopes, List<string> unbalancedBracketScopes)
{
    private readonly Func<List<string>, bool>[] _balancedBracketScopesDelegates = CreateBalancedBracketScopes(balancedBracketScopes);
    private readonly Func<List<string>, bool>[] _unbalancedBracketScopesDelegates = CreateUnbalancedBracketScopes(unbalancedBracketScopes);
    private bool AllowAny { get; } = balancedBracketScopes.Any(x => x.Equals('*'));

    private static ReadOnlySpan<Func<List<string>, bool>> CreateBalancedBracketScopes(List<string> balancedBracketScopes)
    {
        SpanOwner<Func<List<string>, bool>> result = default;

        foreach (var selector in balancedBracketScopes)
        {
            if ("*".Equals(selector))
            {
                return [];
            }

            var matcher = Matcher.Matcher.CreateMatchers(selector);
            result = new(matcher.Count);
            int i = 0;

            foreach (var matches in matcher)
            {
                // result.Add(matches.Matcher);
                result[i++] = matches.Matcher;
            }
        }

        return result.Span;
    }

    private static ReadOnlySpan<Func<List<string>, bool>> CreateUnbalancedBracketScopes(List<string> unbalancedBracketScopes)
    {
        SpanOwner<Func<List<string>, bool>> result = default;

        foreach (var selector in unbalancedBracketScopes)
        {
            var matcher = Matcher.Matcher.CreateMatchers(selector);
            int i = 0;

            foreach (var matches in matcher)
            {
                result[i++] = matches.Matcher;
            }
        }

        return result.Span;
    }

    internal bool MatchesAlways => AllowAny && _unbalancedBracketScopesDelegates.Length == 0;

    internal bool MatchesNever => !AllowAny && _balancedBracketScopesDelegates.Length == 0;

    internal bool Match(List<string> scopes)
    {
        foreach (var excluder in _unbalancedBracketScopesDelegates)
        {
            if (excluder.Invoke(scopes))
            {
                return false;
            }
        }

        foreach (var includer in _balancedBracketScopesDelegates)
        {
            if (includer.Invoke(scopes))
            {
                return true;
            }
        }

        return AllowAny;
    }
}
