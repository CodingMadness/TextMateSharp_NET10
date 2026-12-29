using TextMateSharp.Grammars;

namespace TextMateSharp.Model;

public class TMState(TMState? parentEmbedderState, IStateStack? ruleStatck)
{
    private readonly TMState? _parentEmbedderState = parentEmbedderState;

    public IStateStack? RuleStack { get; set; } = ruleStatck;

    public TMState Clone()
    {
        var parentEmbedderStateClone = _parentEmbedderState != null ? 
            _parentEmbedderState.Clone() : null;

        return new TMState(parentEmbedderStateClone, RuleStack);
    }

    public override bool Equals(object? other)
    {
        if (!(other is TMState))
        {
            return false;
        }

        var otherState = (TMState)other;

        return Equals(_parentEmbedderState, otherState._parentEmbedderState) &&
               Equals(RuleStack, otherState.RuleStack);
    }

    public override int GetHashCode()
    {
        return (_parentEmbedderState?.GetHashCode() ?? 0) + (RuleStack?.GetHashCode() ?? 0);
    }

}