namespace TextMateSharp.Grammars;

public interface ITokenizeLineResult
{
    PooledTokens Tokens { get; }
    IStateStack RuleStack { get; }
}
