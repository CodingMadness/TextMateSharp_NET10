using System.Collections.Generic;

namespace TextMateSharp.Model;

public class TMToken(int startIndex, List<string> scopes)
{
    public int StartIndex { get; private set; } = startIndex;
    public List<string> Scopes { get; private set; } = scopes;
}