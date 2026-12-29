using System;
using System.Collections.Generic;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Grammars;

internal sealed class TokenizeLineResult : ITokenizeLineResult
{
    public PooledITokens ITokens { get; }
    public IStateStack RuleStack { get; }
    public bool StoppedEarly { get; private set; }
    
    internal TokenizeLineResult(ReadOnlySpan<IToken> tokens, IStateStack ruleStack, bool stoppedEarly)
    {
        ITokens = new(){Capacity =  tokens.Length};
        IList<IToken> tokenList = ITokens;
        tokenList.CopyFrom(tokens);
        RuleStack = ruleStack;
        StoppedEarly = stoppedEarly;
    }
}
