using System;

namespace TextMateSharp.Internal.Matcher;

public sealed class MatcherWithPriority<T>
{
    public Func<T,bool> Matcher { get; private set; }
    public int Priority { get; private set; }

    internal MatcherWithPriority(Func<T,bool> matcher, int priority)
    {
        Matcher = matcher;
        Priority = priority;
    }
}
