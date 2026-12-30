using System;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Grammars;

public interface ITokenizeLineResult<TToken> where TToken : IToken
{
    ReadOnlyMemory<TToken> Tokens { get; }
    IStateStack RuleStack { get; }
    bool StoppedEarly { get; }
    int? StopOffset { get; }
    IStateStack EndStateStack { get; }
}
