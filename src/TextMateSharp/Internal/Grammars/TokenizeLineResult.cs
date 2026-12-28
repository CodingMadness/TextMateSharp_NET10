global using TokenBuffer = DotNext.Buffers.SpanOwner<TextMateSharp.Grammars.IToken>; 
using System;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Grammars;

internal sealed class TokenizeLineResult : ITokenizeLineResult
{
    public TokenBuffer Tokens { get; private set; }
    public IStateStack RuleStack { get; private set; }
    public bool StoppedEarly { get; private set; }
    internal TokenizeLineResult(ReadOnlySpan<IToken> tokens, IStateStack ruleStack, bool stoppedEarly)
    {
        Tokens = tokens;
        RuleStack = ruleStack;
        StoppedEarly = stoppedEarly;
    }
}
