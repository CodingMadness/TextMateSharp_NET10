using System.Collections.Generic;

namespace TextMateSharp.Grammar;

public interface IToken
{
    int StartIndex { get; set; }

    int EndIndex { get; }

    int Length { get; }

    List<string> Scopes { get;}
}