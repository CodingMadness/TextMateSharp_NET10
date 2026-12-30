using System;
using System.Collections.Generic;
using DotNext.Runtime;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Grammars;

internal readonly record struct TokenizationResult<TToken>(int? StopOffset,
                                                           IStateStack EndStateStack,
                                                           ReadOnlyMemory<TToken> Tokens,
                                                           IStateStack RuleStack,
                                                           bool StoppedEarly)
    : ITokenizeLineResult<TToken> where  TToken : IToken;

 