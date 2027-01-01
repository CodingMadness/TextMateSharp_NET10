global using MatchDelegate = System.Func<System.Collections.Generic.IList<System.ReadOnlyMemory<char>>, bool>;
global using StringList = System.Collections.Generic.IList<System.ReadOnlyMemory<char>>;

namespace TextMateSharp.Internal.Grammars;

public sealed record TokenTypeMatcher(int Typ, MatchDelegate Matcher);
