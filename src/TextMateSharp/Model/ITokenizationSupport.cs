using System;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Model;

public interface ITokenizationSupport<TToken> where TToken : IToken
{
    IStateStack? GetInitialState();
    TokenizationResult<TToken> Tokenize(LineText line, IStateStack? state, TimeSpan timeLimit);
    TokenizationResult<TToken> Tokenize(LineText line, IStateStack? state, int offsetDelta, int maxLen, TimeSpan timeLimit);
}
