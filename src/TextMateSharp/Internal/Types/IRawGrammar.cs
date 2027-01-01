using System;
using System.Collections.Generic;
using System.Text;

namespace TextMateSharp.Internal.Types;

public interface IRawGrammar
{
    IRawGrammar Clone();

    IRawRepository? Repository { get; }

    ReadOnlyMemory<char>? ScopeName { get; }

    IList<IRawRule>? Patterns { get; }

    Dictionary<ReadOnlyMemory<char>, IRawRule>? Injections { get; }

    public object TestKeys => Injections.Keys;

    ReadOnlyMemory<char>? InjectionSelector { get; }

    Lazy<StringBuilder>? FileTypes { get; }

    ReadOnlyMemory<char>? Name { get; }

    ReadOnlyMemory<char>? FirstLineMatch { get; }
}
