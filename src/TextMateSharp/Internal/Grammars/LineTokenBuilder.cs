using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

public interface IToken
{
    int Start { get; init; }
    int End { get; }
    int Length => End - Start;
    bool StartAtLastChar(int sourceLen) => Start == sourceLen - 1;
}

public readonly record struct ScopeToken(int Start, int End, IList<string> Scopes) : IToken;

public readonly record struct BinaryToken(int Start, int End, int Metadata) : IToken;

internal sealed class LineTokenBuilder
{
    // used only if _emitBinaryTokens is false.
    private readonly List<IToken> _tokens;
    // used only if _emitBinaryTokens is true.
    private int _lastTokenEndIndex;
    private readonly bool _emitBinaryTokens;
    private readonly List<TokenTypeMatcher> _tokenTypeOverrides;
    private readonly BalancedBracketSelectors? _balancedBracketSelectors;

    internal LineTokenBuilder(
        bool emitBinaryTokens,
        List<TokenTypeMatcher> tokenTypeOverrides,
        BalancedBracketSelectors? balancedBracketSelectors)
    {
        _emitBinaryTokens = emitBinaryTokens;
        _tokens = [];
        _tokenTypeOverrides = tokenTypeOverrides;
        _balancedBracketSelectors = balancedBracketSelectors;
    }

    internal void BuildTokensFromScopes(AttributedScopeStack scopesList, int endIndex)
    {
        if (_lastTokenEndIndex >= endIndex)
            return;

        if (_emitBinaryTokens)
        {
            var metadata = scopesList.TokenAttributes;
            var containsBalancedBrackets = _balancedBracketSelectors?.MatchesAlways;

            if (_tokenTypeOverrides.Count > 0 || _balancedBracketSelectors is { MatchesAlways: false, MatchesNever: false })
            {
                var scopes2 = scopesList.ScopeNames;

                metadata = _tokenTypeOverrides.Where(tokenType => tokenType.Matcher(scopes2)).Aggregate(metadata,
                    (current, tokenType) =>
                        EncodedTokenAttributes.Define(
                            current, 
                            0,
                            tokenType.Type,
                            null,
                            FontStyle.NotSet,
                            0,
                            0));
                
                if (_balancedBracketSelectors != null)
                    containsBalancedBrackets = _balancedBracketSelectors.Match(scopes2);
            }

            if (containsBalancedBrackets is not null && (bool)containsBalancedBrackets)
            {
                metadata = EncodedTokenAttributes.Define(
                    metadata, 0, OptionalStandardTokenType.NotSet,
                    containsBalancedBrackets, FontStyle.NotSet, 0, 0);
            }

            if (_tokens.HasMetaData(metadata, ^1))
            {
                var last = (_tokens[^1] as BinaryToken)!;
                _tokens[^1] = last with { End = endIndex };
                _lastTokenEndIndex = endIndex;
                return;
            }

            int start = _lastTokenEndIndex < 0 ? 0 : _lastTokenEndIndex;
            _tokens.Add(new BinaryToken(start, endIndex, metadata));
            _lastTokenEndIndex = endIndex;
        }
        else
        {
            var scopes = scopesList.ScopeNames;
            _tokens.Add(new ScopeToken(_lastTokenEndIndex < 0 ? 0 : _lastTokenEndIndex, endIndex, scopes));
            _lastTokenEndIndex = endIndex;
        }
    }

    internal ReadOnlySpan<IToken> GetResult(StateStack stack, int lineLength)
    {
        Index fromEnd = ^1;

        if (_tokens.Count > 0 && _tokens[fromEnd].StartAtLastChar(lineLength))
        {
            _tokens.RemoveManyFrom(fromEnd);

            if (_tokens.Count == 0)
            {
                _lastTokenEndIndex = -1;
                BuildTokensFromScopes(stack.ContentNameScopesList, lineLength);
               // _tokens[fromEnd] = (_tokens[fromEnd] as ScopeToken) with { Start = 0 };
            }
        }
        return CollectionsMarshal.AsSpan(_tokens);
    }
}
