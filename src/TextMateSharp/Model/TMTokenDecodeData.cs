using System;
using System.Collections.Generic;

namespace TextMateSharp.Model;

public class TMTokenDecodeData(ReadOnlySpan<char> scopes, Dictionary<int, Dictionary<int, bool>> scopeTokensMaps)
{
    public string[] Scopes { get; private set; } = scopes;
    public Dictionary<int, Dictionary<int, bool>> ScopeTokensMaps { get; private set; } = scopeTokensMaps;
}

