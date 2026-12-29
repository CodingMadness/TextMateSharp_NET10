namespace TextMateSharp.Grammars;

public interface ITokenizeLineResult
{
    PooledITokens ITokens { get; }
    IStateStack RuleStack { get; }
}
