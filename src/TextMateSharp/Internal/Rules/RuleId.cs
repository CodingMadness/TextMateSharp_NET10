using System;
using DotNext;

namespace TextMateSharp.Internal.Rules;

public sealed class RuleId : IEquatable<RuleId>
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

    public static RuleId Of(int id)
    {
        if (id < 0)
            throw new ArgumentException("[id] must be > 0");
        return new RuleId(id);
    }

    public int Id { get; }

    private RuleId(int id)
    {
        Id = id;
    }

    public bool Equals(RuleId? other)
    {
        return other is not null && BitwiseComparer<int>.Equals(Id, other.Id);
    }
    
    public override bool Equals(object? obj)
    {
        return ReferenceEquals(this, obj) || (obj is RuleId other && Equals(other));
    }

    public override int GetHashCode()
    {
        return Id;
    }

    public override string ToString()
    {
        return Id.ToString();
    }
}