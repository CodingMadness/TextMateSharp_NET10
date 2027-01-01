using System;
using System.Collections.Generic;
using System.Linq;
using TextMateSharp.Grammars;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

public interface IToken
{
    int Start { get; init; }
    int End { get; }
    int Length => End - Start;
}

public readonly record struct ScopeToken(int Start, int End, StringList Scopes) : IToken;

public readonly record struct BinaryToken(int Start, int End, long Metadata) : IToken;

public readonly record struct TokenizationResult<TToken>(
    int? StopOffset,
    IStateStack EndState,
    IList<TToken> Tokens,
    IStateStack? RuleStack,
    bool? StoppedEarly) where TToken : IToken;

// What LineTokenizer needs of a builder, whichever kind of token it makes
public interface ITokenBuilder
{
    void BuildTokensFromScopes(AttributedScopeStack scopesList, int endIndex);
}

public abstract class LineTokenBuilder<TToken>(int? tokenCapacity) : ITokenBuilder where TToken : struct, IToken
{
    protected int LastTokenEnd { get; set; }
    protected IList<TToken> Tokens { get; } = tokenCapacity is not null ? new List<TToken>((int)tokenCapacity) : [];
    // protected IList<ScopeToken> _Tokens => (IList<IToken>)Tokens;
    public IList<TToken> GetTokens(StateStack stack, int lineLength)
    {
        if (Tokens.Count > 0 && Tokens[^1].Start == lineLength - 1)
        {
            // pop produced token for newline
            Tokens.RemoveAt(Tokens.Count - 1);
        }

        if (Tokens.Count == 0)
        {
            LastTokenEnd = -1;
            BuildTokensFromScopes(stack.ContentNameScopesList, lineLength);
            Tokens[^1] = Tokens[^1] with { Start = 0 };
        }

        return Tokens;
    }
    public abstract void BuildTokensFromScopes(AttributedScopeStack scopesList, int endIndex);
}

public sealed class BinaryTokenBuilder(int? tokenCapacity, IList<TokenTypeMatcher> tokenTypeOverrides, BalancedBracketSelectors? balancedBracketSelectors)
    : LineTokenBuilder<BinaryToken>(tokenCapacity)
{
    private bool HasMetaData(int metaData, Index current) =>
        Tokens.Count > 0 && Tokens[current].Start == metaData;

    public override void BuildTokensFromScopes(AttributedScopeStack scopesList, int endIndex)
    {
        var metadata = scopesList.TokenAttributes;
        var containsBalancedBrackets = balancedBracketSelectors?.MatchesAlways;

        if (tokenTypeOverrides.Count > 0 || balancedBracketSelectors is { MatchesAlways: false, MatchesNever: false })
        {
            var scopes2 = scopesList.ScopeNames;

            metadata = tokenTypeOverrides.Where(tokenType => tokenType.Matcher(scopes2)).Aggregate(metadata,
                (current, tokenType) =>
                    EncodedTokenAttributes.Define(
                        current,
                        0,
                        tokenType.Typ,
                        null,
                        FontStyle.NotSet,
                        0,
                        0));

            if (balancedBracketSelectors != null)
                containsBalancedBrackets = balancedBracketSelectors.Match(scopes2);
        }

        if (containsBalancedBrackets is not null && (bool)containsBalancedBrackets)
        {
            metadata = EncodedTokenAttributes.Define(
                metadata, 0, OptionalStandardTokenType.NotSet,
                containsBalancedBrackets, FontStyle.NotSet, 0, 0);
        }

        if (HasMetaData(metadata, ^1))
        {
            var last = (Tokens[^1])!;
            Tokens[^1] = last with { End = endIndex };
            LastTokenEnd = endIndex;
            return;
        }

        int start = LastTokenEnd < 0 ? 0 : LastTokenEnd;
        Tokens.Add(new BinaryToken(start, endIndex, metadata));
        LastTokenEnd = endIndex;
    }

}

public sealed class ScopeTokenBuilder(int? tokenCapacity) : LineTokenBuilder<ScopeToken>(tokenCapacity)
{
    public override void BuildTokensFromScopes(AttributedScopeStack scopesList, int endIndex)
    {
        if (LastTokenEnd >= endIndex)
            return;

        var scopes = scopesList.ScopeNames;
        Tokens.Add(new ScopeToken(LastTokenEnd < 0 ? 0 : LastTokenEnd, endIndex, scopes));
        LastTokenEnd = endIndex;
    }
}

public static class TokenBuilderFactory
{
    public static LineTokenBuilder<TToken> CreateTokenBuilder<TToken>
                                           (int lineLength, bool emitBinaryTokens,
                                           IList<TokenTypeMatcher>? matchers, BalancedBracketSelectors? balancedBracketSelectors)
                                           where TToken : struct, IToken
    {
        LineTokenBuilder<TToken>? tmp;

        if (emitBinaryTokens)
        {
            BinaryTokenBuilder tokenBuilder = new BinaryTokenBuilder(lineLength, matchers!, balancedBracketSelectors);
            tmp = tokenBuilder as LineTokenBuilder<TToken>;
        }
        else
        {
            ScopeTokenBuilder tokenBuilder = new ScopeTokenBuilder(lineLength);
            tmp = tokenBuilder as LineTokenBuilder<TToken>;
        }

        return tmp!;
    }
}
