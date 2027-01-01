using System;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Grammars;

public interface IGrammarRepository
{
    IRawGrammar? Lookup(ReadOnlyMemory<char> scopeName);
    StringList? Injections(ReadOnlyMemory<char> targetScope);
}
