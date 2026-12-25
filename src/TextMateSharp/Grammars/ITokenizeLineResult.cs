namespace TextMateSharp.Grammar;

public interface ITokenizeLineResult
{
    IToken[] Tokens { get; }
    IStateStack RuleStack { get; }
}