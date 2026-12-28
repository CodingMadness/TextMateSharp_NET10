using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;

namespace TextMateSharp.Model;

public class Tokenizer : ITokenizationSupport
{
    private readonly IGrammar? _grammar;
    private readonly DecodeMap _decodeMap;

    public Tokenizer(IGrammar grammar)
    {
        _grammar = grammar;
        _decodeMap = new DecodeMap();
    }

    public TMState GetInitialState()
    {
        return new TMState(null, null);
    }

    public LineTokens? Tokenize(LineText line, TMState state, TimeSpan timeLimit)
    {
        return Tokenize(line, state, 0, 0, timeLimit);
    }

    public LineTokens? Tokenize(LineText line, TMState state, int offsetDelta, int maxLen, TimeSpan timeLimit)
    {
        if (_grammar == null)
            return null;

        var freshState = state != null ? state.Clone() : GetInitialState();

        var effectiveLine = line.Memory;
        if (maxLen > 0 && effectiveLine.Length > maxLen)
            effectiveLine = effectiveLine.Slice(0, maxLen);

        var textMateResult = _grammar.TokenizeLine(effectiveLine, freshState.GetRuleStack(), timeLimit);
        freshState.SetRuleStack(textMateResult.RuleStack);

        // Create the result early and fill in the tokens later
        var tokens = new List<TMToken>();
        string lastTokenType = null;
        var tmResultTokens = textMateResult.Tokens;

        for (int tokenIndex = 0, len = tmResultTokens.Length; tokenIndex < len; tokenIndex++)
        {
            var token = tmResultTokens[tokenIndex];
            var tokenStartIndex = token.Start;
            // Read outside the lock: IToken is an interface, so its getter may take locks of its own
            var scopes = token.Scopes;

            // Grammar locks TokenizeLine but not this decode, and TMModel's thread and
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
        return new LineTokens(tokens, offsetDelta + effectiveLine.Length, freshState);
    }

    private string DecodeTextMateToken(DecodeMap decodeMap, List<string> scopes)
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

            var tokens = decodeMap.getTokenIds(scope);
            prevScopeTokensMaps = new Dictionary<int, bool>(prevScopeTokensMaps);
            foreach (var token in tokens)
            {
                prevScopeTokensMaps[token] = true;
            }
            scopeTokensMaps[level] = prevScopeTokensMaps;
        }

        decodeMap.PrevToken = new TMTokenDecodeData(scopes.ToArray(), scopeTokensMaps);
        return decodeMap.GetToken(prevScopeTokensMaps);
    }
}
