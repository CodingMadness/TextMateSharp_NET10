using System;
using System.Collections.Generic;
using System.IO;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Internal.Parser.reader;
using TextMateSharp.Internal.Types;
using TextMateSharp.Registry.Themes;
using TmTheme = TextMateSharp.Themes.Theme;

namespace TextMateSharp.Registry;

public class Registry(IRegistryOptions locator)
{
    private readonly SyncRegistry syncRegistry = new(TmTheme.CreateFromRawTheme(locator.GetDefaultTheme(), locator));

    public Registry() : this(new DefaultLocator())
    {
    }

    public void SetTheme(IRawTheme theme)
    {
        syncRegistry.Theme = TmTheme.CreateFromRawTheme(theme, locator);
    }

    public StringList ColorMap => syncRegistry.ColorMap;

    public GrammarBase? LoadGrammar(ReadOnlyMemory<char> initialScopeName)
    {
        if (initialScopeName.IsEmpty)
            return null;

        LoadRawGrammars([initialScopeName], initialScopeName);
        return GrammarForScopeName(initialScopeName);
    }

    /// <summary>
    /// Adds a grammarBase of your own kind, made by <paramref Name="factory"/>, and loads the grammars it includes.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A grammarBase with this Scope Name is already loaded, or the grammarBase's definition has another Scope Name.
    /// </exception>
    public GrammarBase AddGrammar(
        Func<GrammarContext, GrammarBase> factory,
        int initialLanguage = 0,
        Dictionary<string, int>? embeddedLanguages = null)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var grammar = factory(new GrammarContext(syncRegistry, syncRegistry)
        {
            InitialLanguage = initialLanguage,
            EmbeddedLanguages = embeddedLanguages
        });

        var includedScopes = syncRegistry.AddGrammar(grammar, locator.GetInjections(grammar.ScopeName.AsMemory()));
        LoadRawGrammars(includedScopes, null);
        return grammar;
    }

    // Loads the grammars and all that they include. Only a failure to load the required one is thrown.
    private void LoadRawGrammars(IEnumerable<ReadOnlyMemory<char>> scopeNames, ReadOnlyMemory<char>? requiredScopeName)
    {
        var remainingScopeNames = new List<ReadOnlyMemory<char>>(scopeNames);
        var seenScopeNames = new List<ReadOnlyMemory<char>>(remainingScopeNames);

        while (remainingScopeNames.Count > 0)
        {
            var scopeName = remainingScopeNames[0];
            remainingScopeNames.RemoveAt(0); // shift();

            if (syncRegistry.Lookup(scopeName) != null)
            {
                continue;
            }

            try
            {
                var grammar = locator.GetGrammar(scopeName);

                if (grammar == null)
                    continue;

                var injections = locator.GetInjections(scopeName);

                var deps = syncRegistry.AddGrammar(grammar, injections);
                foreach (var dep in deps)
                {
                    if (!seenScopeNames.ContainsContent(dep))
                    {
                        seenScopeNames.Add(dep);
                        remainingScopeNames.Add(dep);
                    }
                }
            }
            catch (Exception e)
            {
                if (requiredScopeName is { } required && scopeName.ContentEquals(required))
                {
                    throw new TMException("Unknown location for grammarBase <" + requiredScopeName + ">", e);
                }
            }
        }
    }

    public GrammarBase? LoadGrammarFromPathSync(
        string path,
        int initialLanguage,
        Dictionary<string, int>? embeddedLanguages)
    {
        IRawGrammar rawGrammar;
        using (var stream = File.OpenRead(path))
        {
            rawGrammar = GrammarReader.ReadGrammarSync(stream);
        }
        var scopeName = rawGrammar.ScopeName
            ?? throw new InvalidDataException("The grammarBase has no scopeName.");
        var injections = locator.GetInjections(scopeName.AsMemory());
        syncRegistry.AddGrammar(rawGrammar, injections);
        return GrammarForScopeName(scopeName.AsMemory(), initialLanguage, embeddedLanguages);
    }

    public GrammarBase? GrammarForScopeName(ReadOnlyMemory<char> scopeName)
    {
        return GrammarForScopeName(scopeName, 0, null);
    }

    public GrammarBase? GrammarForScopeName(ReadOnlyMemory<char> scopeName, int initialLanguage, Dictionary<string, int>? embeddedLanguages)
    {
        return syncRegistry.GrammarForScopeName(
            scopeName.ToString(),
            initialLanguage,
            embeddedLanguages,
            null,
            null);
    }

    public TmTheme Theme => syncRegistry.Theme;

    public IRegistryOptions Locator => locator;
}
