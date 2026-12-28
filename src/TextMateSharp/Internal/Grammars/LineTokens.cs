using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TextMateSharp.Grammars;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

internal sealed record BinaryToken(int Start, int End, int MetaDataAsPackedBits) : IToken
{
    Index IToken.Start { get; set; } = Start;

    Index IToken.End => End;

    // A binary token carries its metadata only
    List<string> IToken.Scopes => [];
}

internal sealed record ScopeToken(int Start, int End, IEnumerable<string> Scopes) : IToken
{
    Index IToken.Start { get; set; } = Start;

    Index IToken.End => End;

    List<string> IToken.Scopes => [.. Scopes];
}

internal sealed class LineTokens
{
    // used only if `_emitBinaryTokens` is false.
    private readonly List<IToken> _tokens;
    // used only if _emitBinaryTokens is true.
    private int _lastTokenEndIndex;
    private readonly bool _emitBinaryTokens;
    private readonly List<TokenTypeMatcher> _tokenTypeOverrides;
    private readonly BalancedBracketSelectors? _balancedBracketSelectors;

    internal LineTokens(
        bool emitBinaryTokens,
        List<TokenTypeMatcher> tokenTypeOverrides,
        BalancedBracketSelectors? balancedBracketSelectors)
    {
        _emitBinaryTokens = emitBinaryTokens;
        // if (_emitBinaryTokens)
        // {
        //     _tokens = null;
        //     binaryTokens = [];
        // }
        // else
        // {
        //     _tokens = [];
        //     binaryTokens = null;
        // }
        _tokens = [];
        _tokenTypeOverrides = tokenTypeOverrides;
        _balancedBracketSelectors = balancedBracketSelectors;
    }

    internal void ProduceFromScopes(AttributedScopeStack scopesList, int endIndex)
    {
        if (_lastTokenEndIndex >= endIndex)
            return;

        if (_emitBinaryTokens)
        {
            var metadata = scopesList.TokenAttributes;
            var containsBalancedBrackets = _balancedBracketSelectors?.MatchesAlways;

            if (_tokenTypeOverrides.Count > 0
                || (_balancedBracketSelectors != null
                    && !_balancedBracketSelectors.MatchesAlways
                    && !_balancedBracketSelectors.MatchesNever))
            {
                var scopes2 = scopesList.GetScopeNames();

                foreach (var tokenType in _tokenTypeOverrides)
                {
                    if (tokenType.Matcher.Invoke(scopes2))
                    {
                        metadata = EncodedTokenAttributes.Set(metadata, 0, tokenType.Type, null, FontStyle.NotSet, 0, 0);
                    }
                }
                if (_balancedBracketSelectors != null)
                    containsBalancedBrackets = _balancedBracketSelectors.Match(scopes2);
            }

            if (containsBalancedBrackets.HasValue && containsBalancedBrackets.Value)
            {
                metadata = EncodedTokenAttributes.Set(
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
            var scopes = scopesList.GetScopeNames();
            _tokens.Add(new Token(_lastTokenEndIndex < 0 ? 0 : _lastTokenEndIndex, endIndex, scopes));
            _lastTokenEndIndex = endIndex;
        }
    }

    internal ReadOnlySpan<IToken> GetResult(StateStack stack, int lineLength)
    {
        Index fromEnd = ^1;

        if (_tokens.Count > 0 && _tokens[fromEnd].StartAtLastChar(_tokens.Count))
        {
            _tokens.RemoveManyFrom(fromEnd);

            if (_tokens.Count == 0)
            {
                _lastTokenEndIndex = -1;
                ProduceFromScopes(stack.ContentNameScopesList, lineLength);
                _tokens[fromEnd].Start = 0;
            }
        }
        return CollectionsMarshal.AsSpan(_tokens);
    }
}
