using System;
using System.Collections.Generic;
using System.Linq;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Model;

public class Tokenizer(Grammar grammar) : ITokenizationSupport
{
    private readonly DecodeMap _decodeMap = new();

    public TMState GetInitialState()
    {
        return new TMState(null, null);
    }

    public AllLineTokenBuilder<> Tokenize(LineText line, TMState? state, TimeSpan timeLimit)
    {
        return Tokenize(line, state, 0, 0, timeLimit);
    }

    public AllLineTokenBuilder<> Tokenize(LineText line, TMState? state, int offsetDelta, int maxLen, TimeSpan timeLimit)
    {
        var freshState = state != null ? state.Clone() : GetInitialState();

        var effectiveLine = line.Memory;
        
        if (maxLen > 0 && effectiveLine.Length > maxLen)
            effectiveLine = effectiveLine.Slice(0, maxLen);

        var textMateResult = grammar.TokenizeScopeTokens(effectiveLine, freshState.RuleStack, timeLimit);
        freshState.RuleStack = textMateResult.RuleStack;

        // Create the result early and fill in the tokens later
        var tokens = new List<TMToken>();
        string? lastTokenType = null;
        var tmResultTokens = textMateResult.ITokens;

        for (int tokenIndex = 0, len = tmResultTokens.WrittenCount; tokenIndex < len; tokenIndex++)
        {
            var token = (tmResultTokens[tokenIndex] as ScopeToken)!;
            var tokenStartIndex = token.Start.Value;
            // Read outside the lock: IToken is an interface, so its getter may take locks of its own
            var scopes = token.Scopes;

            // Grammar locks TokenizeScopeTokens but not this decode, and TMModel's thread and
            // ForceTokenization share one Tokenizer
            string tokenType;
            
            lock (_decodeMap)
            {
                tokenType = DecodeTextMateToken(_decodeMap, scopes);
            }

            // do not push a new token if the type is exactly the same (also
            // helps with ligatures)
            if (!tokenType.Equals(lastTokenType))
            {
                tokens.Add(new TMToken(tokenStartIndex + offsetDelta, scopes));
                lastTokenType = tokenType;
            }
        }
        return new AllLineTokenBuilder<>(tokens, offsetDelta + effectiveLine.Length, freshState);
    }

    private string DecodeTextMateToken(DecodeMap decodeMap, IList<string> scopes)
    {
        var prevTokenScopes = decodeMap.PrevToken.Scopes;
        var prevTokenScopesLength = prevTokenScopes.Length;
        var prevTokenScopeTokensMaps = decodeMap.PrevToken.ScopeTokensMaps;

        var scopeTokensMaps = new Dictionary<int, Dictionary<int, bool>>();
        var prevScopeTokensMaps = new Dictionary<int, bool>();
        var sameAsPrev = true;
        
        for (var level = 1/* deliberately skip scope 0 */; level < scopes.Count; level++)
        {
            var scope = scopes[level];

            if (sameAsPrev)
            {
                if (level < prevTokenScopesLength && prevTokenScopes[level].Equals(scope))
                {
                    prevScopeTokensMaps = prevTokenScopeTokensMaps[level];
                    scopeTokensMaps[level] = prevScopeTokensMaps;
                    continue;
                }
                sameAsPrev = false;
            }

            var tokenIDs = decodeMap.GetTokenIds(scope);
            prevScopeTokensMaps = new Dictionary<int, bool>(prevScopeTokensMaps);
            
            foreach (var tokenId in tokenIDs)
            {
                prevScopeTokensMaps[tokenId] = true;
            }
            scopeTokensMaps[level] = prevScopeTokensMaps;
        }

        decodeMap.PrevToken = new TMTokenDecodeData(scopes.ToArray(), scopeTokensMaps);
        return decodeMap.GetToken(prevScopeTokensMaps);
    }
}
