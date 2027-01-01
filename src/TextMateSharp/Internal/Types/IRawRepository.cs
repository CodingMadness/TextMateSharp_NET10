using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Types;

public interface IRawRepository
{
    // IRawRule GetRule(string Name);
    IRawRepository Merge(params IRawRepository[] sources);

    IRawRule? GetProp(ReadOnlySpan<char> name);

    IRawRule? Base { get; set; }

    IRawRule? Self { get; set; }

    ICollection<IRawRule>? Patterns { get; }
}
