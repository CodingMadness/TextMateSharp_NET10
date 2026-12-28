using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Matcher;

public sealed class PriorityBasedMatcher<T> where T : IList<string>
{
    public Func<T, bool> Matcher { get; private set; }
    public int Priority { get; private set; }

    internal PriorityBasedMatcher(Func<T, bool> matcher, int priority)
    {
        Matcher = matcher;
        Priority = priority;
    }
}
