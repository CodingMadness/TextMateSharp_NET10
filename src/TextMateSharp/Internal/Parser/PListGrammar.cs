using System.Collections.Generic;

namespace TextMateSharp.Internal.Parser;

public class PListGrammar(PListObject? parent, bool valueAsArray) : PListObject(parent, valueAsArray)
{
    protected override Dictionary<string, object?> CreateRaw() => new Raw();
}
