using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Grammars;

public sealed class TokenTypeMatcher
{
    internal int Type { get; }
    internal Func<List<string>, bool> Matcher { get; }

    internal TokenTypeMatcher(int type, Func<List<string>, bool> matcher)
    {
        Type = type;
        Matcher = matcher;
    }
}
