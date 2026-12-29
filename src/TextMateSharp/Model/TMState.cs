using TextMateSharp.Grammars;

namespace TextMateSharp.Model;

public sealed class TMState(TMState? parentEmbedderState, IStateStack? ruleStack)
{
    private readonly TMState? _parentEmbedderState = parentEmbedderState;

    public IStateStack? RuleStack { get; } = ruleStack;

    public TMState Clone()
    {
        var parentEmbedderStateClone = _parentEmbedderState?.Clone();

        return new TMState(parentEmbedderStateClone, RuleStack);
    }

    public override bool Equals(object? other)
    {
        if (other is not TMState otherState)
        {
            return false;
        }

        return Equals(_parentEmbedderState, otherState._parentEmbedderState) &&
               Equals(RuleStack, otherState.RuleStack);
    }

    public override int GetHashCode()
    {
        return (_parentEmbedderState?.GetHashCode() ?? 0) + (RuleStack?.GetHashCode() ?? 0);
    }

}