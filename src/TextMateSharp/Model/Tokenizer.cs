using System;
using System.Collections.Generic;
using System.Linq;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Model;

public class Tokenizer(GrammarBase grammarBase) : ITokenizationSupport<ScopeToken>
{
    private readonly DecodeMap _decodeMap = new();

    public IStateStack GetInitialState()
    {
        return StateStack.EMPTY;  
    }

    public TokenizationResult<ScopeToken> Tokenize(LineText line, IStateStack? state, TimeSpan timeLimit)
    {
        return Tokenize(line, state, 0, 0, timeLimit);
    }
    
    public TokenizationResult<ScopeToken> Tokenize(LineText line, IStateStack? state, int offsetDelta, int maxLen, TimeSpan timeLimit)
    {
        var freshState = state ?? GetInitialState();

        var effectiveLine = line.Memory;
        
        if (maxLen > 0 && effectiveLine.Length > maxLen)
            effectiveLine = effectiveLine[..maxLen];

        var (_, _, tmResultTokens, stateStack, _) = grammarBase.TokenizeScopeTokens(effectiveLine, freshState.RuleStack, timeLimit)
            ?? throw new TMException("The root rule of the grammar has no name.");
        freshState.RuleStack = stateStack;

        // Create the result early and fill in the tokens later
        IList<ScopeToken> tokens = new List<ScopeToken>(tmResultTokens.Count);
        ReadOnlyMemory<char>? lastTokenType = null;

        for (int tokenIndex = 0, len = tmResultTokens.Count; tokenIndex < len; tokenIndex++)
        {
            var (tokenStart, _, scopes) = tmResultTokens[tokenIndex];
            // Read outside the lock: IToken is an interface, so its getter may take locks of its own

            // GrammarBase locks TokenizeScopeTokens but not this decode, and TMModel's thread and
            // ForceTokenization share one Tokenizer
            ReadOnlyMemory<char> tokenType;
            
            lock (_decodeMap)
            {
                tokenType = DecodeTextMateToken(_decodeMap, scopes);
            }

            // do not push a new token if the type is exactly the same (also
            // helps with ligatures)
            if (lastTokenType is not { } last || !tokenType.ContentEquals(last))
            {
                tokens.Add(new ScopeToken(tokenStart + offsetDelta, tokenStart, scopes)); //DANGEROUS! I AM NOT SURE IF THIS LINE IS LOGICALLY CORRECT!
                lastTokenType = tokenType;
            }
        }
        // public LineTokens(List<TMToken> tokens, int actualStopOffset, TMState endState)
        return new TokenizationResult<ScopeToken>(offsetDelta + effectiveLine.Length,freshState,tokens, null, null);
    }

    private ReadOnlyMemory<char> DecodeTextMateToken(DecodeMap decodeMap, StringList scopes)
    {
        var prevTokenScopes = decodeMap.PrevToken.Scopes;
        var prevTokenScopesLength = prevTokenScopes.Count;
        var prevTokenScopeTokensMaps = decodeMap.PrevToken.ScopeTokensMaps;

        var scopeTokensMaps = new Dictionary<int, Dictionary<int, bool>>();
        var prevScopeTokensMaps = new Dictionary<int, bool>();
        var sameAsPrev = true;
        
        for (int level = 1/* deliberately skip Scope 0 */; level < scopes.Count; level++)
        {
            var scope = scopes[level];

            if (sameAsPrev)
            {
                if (level < prevTokenScopesLength && prevTokenScopes[level].ContentEquals(scope))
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

        decodeMap.PrevToken = new TMTokenDecodeData(scopes, scopeTokensMaps);
        return decodeMap.GetToken(prevScopeTokensMaps);
    }
}
