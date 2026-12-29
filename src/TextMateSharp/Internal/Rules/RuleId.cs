namespace TextMateSharp.Internal.Rules;

public sealed record RuleId(int id)
{
    public static readonly RuleId NO_RULE = new(0);

    /**
     * This is a special constant to indicate that the end regexp matched.
     */
    public static readonly RuleId END_RULE = new(-1);

    /**
     * This is a special constant to indicate that the while regexp matched.
     */
    public static readonly RuleId WHILE_RULE = new(-2);
}