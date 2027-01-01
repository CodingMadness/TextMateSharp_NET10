using System;
using System.Collections.Generic;
using System.Text;

namespace TextMateSharp.Internal.Types;

public interface IRawGrammar
{
    IRawGrammar Clone();

    IRawRepository? Repository { get; }

    string? ScopeName { get; }

    IList<IRawRule>? Patterns { get; }

    Dictionary<string, IRawRule>? Injections { get; }

    public object? TestKeys => Injections?.Keys;

    string? InjectionSelector { get; }

    Lazy<StringBuilder>? FileTypes { get; }

    string? Name { get; }

    string? FirstLineMatch { get; }
}
