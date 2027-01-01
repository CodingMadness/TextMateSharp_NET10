using System;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Rules;

public interface IGrammarRegistry
{
    IRawGrammar? GetExternalGrammar(ReadOnlyMemory<char> scopeName, IRawRepository repository);
}
