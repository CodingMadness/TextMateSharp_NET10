using System.Collections.Generic;
using System.Linq;

using PooledDelegates = DotNext.Buffers.PoolingArrayBufferWriter<System.Func<System.Collections.Generic.IList<string>, bool>>;

namespace TextMateSharp.Internal.Grammars;

public sealed class BalancedBracketSelectors(IList<string> balancedBracketScopes, IList<string> unbalancedBracketScopes)
{
    private readonly PooledDelegates _balancedBracketScopesDelegates = CreateBalancedBracketScopes(balancedBracketScopes);
    private readonly PooledDelegates _unbalancedBracketScopesDelegates = CreateUnbalancedBracketScopes(unbalancedBracketScopes);
    private bool AllowAny { get; } = balancedBracketScopes.Any(x => x.Equals("*"));

    private static PooledDelegates CreateBalancedBracketScopes(IList<string> balancedBracketScopes)
    {
        PooledDelegates predicateBuffer = new();

        foreach (var selector in balancedBracketScopes)
        {
            if ("*".Equals(selector))
            {
                return [];
            }

            var matcher = Matcher.Matcher.CreateMatchers(selector);
            predicateBuffer = new() { Capacity = matcher.Count };

            foreach (var matches in matcher)
            {
                predicateBuffer.Add(matches.Matcher);
            }
        }

        return predicateBuffer;
    }

    private static PooledDelegates CreateUnbalancedBracketScopes(IList<string> unbalancedBracketScopes)
    {
        PooledDelegates result = new();

        foreach (var selector in unbalancedBracketScopes)
        {
            var matcher = Matcher.Matcher.CreateMatchers(selector);

            result = new() { Capacity = matcher.Count };

            foreach (var matches in matcher)
            {
                result.Add(matches.Matcher);
            }
        }

        return result;
    }

    internal bool MatchesAlways => AllowAny && _unbalancedBracketScopesDelegates.WrittenCount == 0;

    internal bool MatchesNever => !AllowAny && _balancedBracketScopesDelegates.WrittenCount == 0;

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
