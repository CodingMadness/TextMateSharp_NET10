using System;

namespace TextMateSharp.Grammars;

public interface ITokenizeLineResult<out TTokenSpan> where TTokenSpan : allows ref struct
{
    TTokenSpan Tokens { get; }
    IStateStack RuleStack { get; }
    bool StoppedEarly { get; }
    int StopOffset { get; }
    IStateStack EndState { get; }
}
