using System;
using System.Text;

namespace TextMateSharp.Grammars;

public interface IGrammar
{
    bool IsCompiling { get; }
    string? Name { get; }
    string ScopeName { get; }
    Lazy<StringBuilder>? FileTypes { get; }
    ITokenizeLineResult TokenizeLine(LineText lineText);
    ITokenizeLineResult TokenizeLine(LineText lineText, IStateStack? prevState, TimeSpan timeLimit);
}
