using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Grammars;

public interface IGrammarRepository
{
    IRawGrammar? Lookup(ReadOnlyMemory<char> scopeName);
    IList<ReadOnlyMemory<char>>? Injections(ReadOnlyMemory<char> targetScope);
}