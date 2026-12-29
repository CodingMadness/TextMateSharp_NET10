using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TextMateSharp.Internal.Types;

public interface IRawRepository
{
    // IRawRule GetRule(string name);
    IRawRepository Merge(params IRawRepository[] sources);

    IRawRule? GetProp(string name);

    [DisallowNull]
    IRawRule? Base { get; set; }

    [DisallowNull]
    IRawRule? Self { get; set; }

    ICollection<IRawRule>? Patterns { get; }
}
