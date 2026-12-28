using System;
using System.Collections.Generic;

namespace TextMateSharp.Grammars;

public interface IToken
{
    Index Start { get; set; }
    Index End { get; }
    List<string> Scopes { get; }
    int Length => End.Value - Start.Value;
    bool StartAtLastChar(int collectionLen) => Start.Value == (collectionLen - 1);    
    public string ToString() => $"{{Start: {Start}, End: {End}}}";
}
