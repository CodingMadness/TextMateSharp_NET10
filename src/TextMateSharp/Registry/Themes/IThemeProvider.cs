using System;
using System.Collections.Generic;

namespace TextMateSharp.Themes;

public interface IThemeProvider
{
    List<ThemeTrieElementRule> ThemeMatch(StringList scopeNames);

    ThemeTrieElementRule Defaults { get; }
}
