using System;

namespace TextMateSharp.Grammars;

public interface IToken
{
    Index Start { get; }
    Index End { get; }
    int Length => End.Value - Start.Value;
    public string? ToString() => $"{{Start: {Start}, End: {End}}}";
}
