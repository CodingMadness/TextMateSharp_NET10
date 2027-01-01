using System.Collections.Generic;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

public sealed record BasicScopeAttributes(int LanguageId, int TokenType, IList<ThemeTrieElementRule> ThemeData);
