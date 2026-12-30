using System;
using TextMateSharp.Grammars;

namespace TextMateSharp.Model;

public interface ITokenizationSupport<TTokenizeLineResult> where TTokenizeLineResult : ITokenizeLineResult<TTokenizeLineResult>
{
    TTokenizeLineResult GetInitialState();
    TTokenizeLineResult Tokenize(LineText line, TTokenizeLineResult? state, TimeSpan timeLimit);
    TTokenizeLineResult TokenizeLineText(LineText line, TTokenizeLineResult? state, int offsetDelta, int maxLen, TimeSpan timeLimit);
}
