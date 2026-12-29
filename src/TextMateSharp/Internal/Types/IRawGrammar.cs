using System;
using System.Collections.Generic;
using System.Text;

namespace TextMateSharp.Internal.Types;

public interface IRawGrammar
{
    IRawGrammar Clone();

    IRawRepository? GetRepository();

    string? GetScopeName();

    ICollection<IRawRule>? GetPatterns();
    
    Dictionary<string, IRawRule>? GetInjections();

    string? GetInjectionSelector();

    Lazy<StringBuilder>? GetFileTypes();

    string? GetName();

    string? GetFirstLineMatch();
}
