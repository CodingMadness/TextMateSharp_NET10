using System;
using System.Numerics;
using System.Text;
using TextMateSharp.Extensions;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Internal.Rules;

namespace TextMateSharp.Grammars;

public interface IStateStack
{
    int Depth { get; }
    RuleId RuleId { get; }
    ReadOnlyMemory<char>? EndRule { get; }
    IStateStack? RuleStack { get; set; }
}

public sealed class StateStack : IStateStack, IEquatable<StateStack>, IEqualityOperators<StateStack, StateStack, bool>
{
    // Has no rule and no Scopes: an empty Scope stack stands for the latter, so that every StateStack has its Scopes lists
    public static readonly StateStack EMPTY = new(
        null,
        RuleId.NO_RULE,
        0,
        0,
        false,
        null,
        new AttributedScopeStack(null, ReadOnlyMemory<char>.Empty, 0),
        new AttributedScopeStack(null, ReadOnlyMemory<char>.Empty, 0));

    public StateStack? Parent { get; }
    public int Depth { get; }
    public RuleId RuleId { get; }
    public ReadOnlyMemory<char>? EndRule { get; }
    public IStateStack? RuleStack { get; set; }
    internal AttributedScopeStack NameScopesList { get; }
    internal AttributedScopeStack ContentNameScopesList { get; }
    internal bool BeginRuleCapturedEOL { get; }
    public int EnterPos { get; private set; }
    public int AnchorPos { get; private set; }

    // Precomputed hash code - uses parent's cached hash to avoid O(n) recursion.
    // Safe as long as hash-participating fields (Depth, RuleId, EndRule, Parent,
    // ContentNameScopesList) are not mutated after construction
    private readonly int _hashCode;

    internal StateStack(
        StateStack? parent,
        RuleId ruleId,
        int enterPos,
        int anchorPos,
        bool beginRuleCapturedEOL,
        ReadOnlyMemory<char>? endRule,
        AttributedScopeStack nameScopesList,
        AttributedScopeStack contentNameScopesList)
    {
        Parent = parent;
        Depth = Parent is not null ? Parent.Depth + 1 : 1;
        RuleId = ruleId;
        BeginRuleCapturedEOL = beginRuleCapturedEOL;
        EndRule = endRule;
        NameScopesList = nameScopesList;
        ContentNameScopesList = contentNameScopesList;
        EnterPos = enterPos;
        AnchorPos = anchorPos;
        _hashCode = ComputeHashCode(parent, ruleId, endRule, Depth, contentNameScopesList);
    }

    /// <summary>
    /// A structural equals check. Does not take into account <c>ContentNameScopesList</c>.
    /// The consideration for <c>ContentNameScopesList</c> is handled separately in the <c>AttributedScopeStack.Equals</c> method.
    /// Iterative to avoid StackOverflowException on deep stacks.
    /// </summary>
    private static bool StructuralEquals(StateStack? a, StateStack? b)
    {
        while (true)
        {
            // Use ReferenceEquals to avoid infinite recursion through operator ==
            if (ReferenceEquals(a, b))
            {
                return true;
            }
            if (a is null || b is null)
            {
                // End of list reached only for one
                return false;
            }
            // Null-safe text equality on EndRule,
            // matching Java upstreams Objects.equals() semantics
            if (a.Depth != b.Depth || !a.RuleId.Equals(b.RuleId) || (a.EndRule is not null && !a.EndRule.Value.ContentEquals(b.EndRule)))
            {
                return false;
            }

            // Go to previous pair
            a = a.Parent;
            b = b.Parent;
        }
    }

    /// <summary>
    /// Determines whether two StateStack instances are equal by comparing their structure and associated Scope
    /// lists.
    /// </summary>
    /// <remarks>This method first checks for reference equality and null values before comparing
    /// precomputed hash codes for efficiency. If necessary, it performs a structural comparison of the StateStack
    /// instances and their associated Scope lists. This method is intended for internal use to support equality
    /// operations.</remarks>
    /// <param Name="a">The first StateStack instance to compare, or null.</param>
    /// <param Name="b">The second StateStack instance to compare, or null.</param>
    /// <returns>true if both StateStack instances are equal; otherwise, false.</returns>
    private static bool Equals(StateStack? a, StateStack? b)
    {
        // Use ReferenceEquals to avoid infinite recursion through operator ==
        if (ReferenceEquals(a, b))
        {
            return true;
        }
        if (a is null || b is null)
        {
            return false;
        }

        // Precomputed hash codes let us reject non-equal pairs in O(1)
        // before walking the O(n) parent chain in StructuralEquals
        if (a._hashCode != b._hashCode)
        {
            return false;
        }

        return StructuralEquals(a, b) &&
               // Null-safe comparison via the internal static method on AttributedScopeStack
               AttributedScopeStack.Equals(a.ContentNameScopesList, b.ContentNameScopesList);
    }

    /// <summary>
    /// Determines whether the specified StateStack instance is equal to the current instance.
    /// </summary>
    /// <param Name="other">The StateStack instance to compare with the current instance.</param>
    /// <returns>true if the specified StateStack instance is equal to the current instance; otherwise, false.</returns>
    public bool Equals(StateStack? other)
    {
        return Equals(this, other);
    }

    /// <summary>
    /// Determines whether the specified object is equal to the current StateStack instance.
    /// </summary>
    /// <remarks>This method overrides Object.Equals to provide value equality specific to StateStack
    /// instances. Use this method to compare StateStack objects for logical equivalence rather than reference
    /// equality.</remarks>
    /// <param Name="other">The object to compare with the current StateStack. Must be of type StateStack to be considered for equality.</param>
    /// <returns>true if the specified object is a StateStack and is equal to the current instance; otherwise, false.</returns>
    public override bool Equals(object? other)
    {
        if (other is StateStack stackElement)
        {
            return Equals(this, stackElement);
        }

        return false;
    }

    /// <summary>
    /// Returns a hash code for the current instance.
    /// </summary>
    /// <remarks>The hash code is used in hash-based collections such as hash tables. Equal objects
    /// must return the same hash code for correct behavior in these collections.</remarks>
    /// <returns>An integer that represents the hash code for this instance.</returns>
    public override int GetHashCode()
    {
        return _hashCode;
    }

    /// <summary>
    /// Determines whether two StateStack instances are equal.
    /// </summary>
    /// <remarks>This operator uses the Equals method to determine equality. When implementing
    /// equality operators, it is recommended to also override the Equals(object) and GetHashCode() methods to
    /// ensure consistent behavior.</remarks>
    /// <param Name="left">The first StateStack instance to compare.</param>
    /// <param Name="right">The second StateStack instance to compare.</param>
    /// <returns>true if the specified StateStack instances are equal; otherwise, false.</returns>
    public static bool operator ==(StateStack? left, StateStack? right)
    {
        return Equals(left, right);
    }

    /// <summary>
    /// Determines whether two instances of the StateStack class are not equal.
    /// </summary>
    /// <remarks>This operator uses the Equals method to compare the specified instances.</remarks>
    /// <param Name="left">The first StateStack instance to compare.</param>
    /// <param Name="right">The second StateStack instance to compare.</param>
    /// <returns>true if the two StateStack instances are not equal; otherwise, false.</returns>
    public static bool operator !=(StateStack? left, StateStack? right)
    {
        return !Equals(left, right);
    }

    /// <summary>
    /// Computes a hash code using multiply-accumulate (factor 31) for good
    /// distribution. References <c>parent._hashCode</c> instead of calling
    /// <c>parent.GetHashCode()</c> to keep this O(1) per node rather than O(n).
    /// Builds incrementally on parent's hash.
    /// </summary>
    private static int ComputeHashCode(
        StateStack? parent,
        RuleId ruleId,
        ReadOnlyMemory<char>? endRule,
        int depth,
        AttributedScopeStack contentNameScopesList)
    {
        const int primeFactor = 31; // Common prime factor for multiply-accumulate hash code
        unchecked
        {
            var hash = parent?._hashCode ?? 0;
            hash = hash * primeFactor + contentNameScopesList.GetHashCode();
            hash = hash * primeFactor + (endRule is { } rule ? string.GetHashCode(rule.Span) : 0);
            hash = hash * primeFactor + ruleId.GetHashCode();
            return hash * primeFactor + depth;
        }
    }

    public void Reset()
    {
        var el = this;
        // Use ReferenceEquals to bypass overloaded != operator for performance
        while (el is not null)
        {
            el.EnterPos = -1;
            el.AnchorPos = -1;
            el = el.Parent;
        }
    }

    public StateStack? Pop()
    {
        return Parent;
    }

    public StateStack SafePop()
    {
        // Use ReferenceEquals to bypass overloaded != operator for performance
        if (Parent is not null)
        {
            return Parent;
        }
        return this;
    }

    internal StateStack Push(
        RuleId ruleId,
        int enterPos,
        int anchorPos,
        bool beginRuleCapturedEOL,
        ReadOnlyMemory<char>? endRule,
        AttributedScopeStack nameScopesList,
        AttributedScopeStack contentNameScopesList)
    {
        return new StateStack(
            this,
            ruleId,
            enterPos,
            anchorPos,
            beginRuleCapturedEOL,
            endRule,
            nameScopesList,
            contentNameScopesList);
    }

    public Rule? GetRule(IRuleRegistry grammar)
    {
        return grammar.GetRule(RuleId);
    }

    public override string ToString()
    {
        var ruleIds = new RuleId?[Depth];
        StateStack? current = this;

        for (var i = Depth - 1; i >= 0; i--)
        {
            ruleIds[i] = current?.RuleId;
            current = current?.Parent;
        }

        const int estimatedCharsPerRuleId = 8;
        var builder = new StringBuilder(16 + Depth * estimatedCharsPerRuleId);
        builder.Append('[');

        for (var i = 0; i < Depth; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append('(');
            builder.Append(ruleIds[i]); //, TODO-${this.nameScopesList}, TODO-${this.contentNameScopesList})`;
            builder.Append(')');
        }

        builder.Append(']');
        return builder.ToString();
    }

    internal StateStack WithContentNameScopesList(AttributedScopeStack contentNameScopesList)
    {
        // Null-safe comparison matching Java upstreams Objects.equals() pattern
        if (AttributedScopeStack.Equals(ContentNameScopesList, contentNameScopesList))
        {
            return this;
        }
        return new StateStack(
            Parent,
            RuleId,
            EnterPos,
            AnchorPos,
            BeginRuleCapturedEOL,
            EndRule,
            NameScopesList,
            contentNameScopesList);
    }

    public StateStack WithEndRule(ReadOnlyMemory<char> endRule)
    {
        if (EndRule is { } current && current.ContentEquals(endRule))
        {
            return this;
        }
        return new StateStack(
            Parent,
            RuleId,
            EnterPos,
            AnchorPos,
            BeginRuleCapturedEOL,
            endRule,
            NameScopesList,
            ContentNameScopesList);
    }

    /// <summary>
    /// Determines whether the current state stack shares the same rule as the specified state stack.
    /// </summary>
    /// <remarks>The comparison traverses the parent state stacks of both instances and checks for a
    /// matching rule identifier and entry position. This method can be used to determine if two state stacks are
    /// associated with the same parsing rule in a grammarBase.</remarks>
    /// <param Name="other">The state stack to compare with the current instance. This parameter cannot be null.</param>
    /// <returns>true if the current state stack and the specified state stack share the same rule; otherwise, false.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the other parameter is null.</exception>
    public bool HasSameRuleAs(StateStack other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var el = this;

        // Use ReferenceEquals to bypass overloaded != operator for performance
        while (el is not null && el.EnterPos == other.EnterPos)
        {
            if (el.RuleId.Equals(other.RuleId))
            {
                return true;
            }
            el = el.Parent;
        }
        return false;
    }
}
