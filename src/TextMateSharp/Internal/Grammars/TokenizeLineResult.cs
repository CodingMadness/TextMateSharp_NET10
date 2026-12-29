using System;
using System.Collections.Generic;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Grammars;

internal sealed class TokenizeLineResult : ITokenizeLineResult
{
    public PooledTokens Tokens { get; }
    public IStateStack RuleStack { get; }
    public bool StoppedEarly { get; private set; }
    
    internal TokenizeLineResult(ReadOnlySpan<IToken> tokens, IStateStack ruleStack, bool stoppedEarly)
    {
        Tokens = new(){Capacity =  tokens.Length};
        IList<IToken> tokenList = Tokens;
        tokenList.CopyFrom(tokens);
        RuleStack = ruleStack;
        StoppedEarly = stoppedEarly;
    }
}
