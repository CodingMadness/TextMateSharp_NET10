using System;
using System.Collections.Generic;
using System.Text;

namespace TextMateSharp.Internal.Types;

public interface IRawGrammar
{
    IRawGrammar Clone();

    IRawRepository? Repository { get; }

    string? ScopeName { get; }

    ICollection<IRawRule>? Patterns { get; }
    
    Dictionary<string, IRawRule>? Injections { get; }

    string? InjectionSelector { get; }

    Lazy<StringBuilder>? FileTypes { get; }

    string? Name { get; }

    string? FirstLineMatch { get; }
}
