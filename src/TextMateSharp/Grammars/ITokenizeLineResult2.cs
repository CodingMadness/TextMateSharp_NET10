namespace TextMateSharp.Grammar;

public interface ITokenizeLineResult2
{
    int[] Tokens { get; }
    IStateStack RuleStack { get; }
}