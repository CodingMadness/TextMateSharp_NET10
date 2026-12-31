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
    
    Dictionary<ReadOnlyMemory<char>, IRawRule>? Injections { get; }

    ReadOnlyMemory<char>? InjectionSelector { get; }

    Lazy<StringBuilder>? FileTypes { get; }

    ReadOnlyMemory<char>? Name { get; }

    ReadOnlyMemory<char>? FirstLineMatch { get; }
}
