using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Themes;

namespace TextMateSharp.Grammars;

/// <summary>
/// What a <see cref="GrammarBase"/> needs from its surroundings: other grammars, the theme and the token settings.
/// </summary>
public sealed class GrammarContext
{
    public GrammarContext(IGrammarRepository repository, IThemeProvider themeProvider)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(themeProvider);

        Repository = repository;
        ThemeProvider = themeProvider;
    }

    public IGrammarRepository Repository { get; }
    public IThemeProvider ThemeProvider { get; }
    public int InitialLanguage { get; init; }
    public Dictionary<ReadOnlyMemory<char>, int>? EmbeddedLanguages { get; init; }
    public Dictionary<ReadOnlyMemory<char>, int>? TokenTypes { get; init; }
    public BalancedBracketSelectors? BalancedBracketSelectors { get; init; }
}
