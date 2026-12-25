using System.Collections.Generic;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Grammar;

public interface IGrammarRepository
{
    IRawGrammar Lookup(string scopeName);
    ICollection<string> Injections(string targetScope);
}