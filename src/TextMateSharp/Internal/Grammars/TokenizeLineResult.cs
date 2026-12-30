using System;
using System.Collections.Generic;
using DotNext.Runtime;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Grammars;

internal readonly record struct TokenizationResult<TToken>(int StopOffset, IStateStack EndState, ValueReference<TToken> TokensRef, IStateStack RuleStack, bool StoppedEarly)
    : ITokenizeLineResult<ReadOnlySpan<TToken>> where  TToken : IToken
{
    public ReadOnlySpan<TToken> Tokens => TokensRef;
}

 