namespace TextMateSharp.Grammars;

public interface ITokenizeLineResult
{
    TokenBuffer Tokens { get; }
    IStateStack RuleStack { get; }
}
