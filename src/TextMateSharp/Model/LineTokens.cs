using System.Collections.Generic;

namespace TextMateSharp.Model;

public class LineTokens(List<TMToken> tokens, int actualStopOffset, TMState? endState)
{
    public List<TMToken> Tokens { get; private set; } = tokens;
    public int ActualStopOffset { get; set; } = actualStopOffset;
    public TMState? EndState { get; set; } = endState;
}