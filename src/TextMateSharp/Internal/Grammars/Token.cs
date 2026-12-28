using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Grammars;

class Token(int startIndex, int endIndex, List<string> scopes) : IToken
{
    public List<string> Scopes { get; private set; } = scopes;

    public Index Start { get; set; } = startIndex;

    public Index End => endIndex;

    public override string ToString()
    {
        return $"{{Start: {Start}, End: {End}, Scopes: {string.Join(",", Scopes)}}}";
    }
}
