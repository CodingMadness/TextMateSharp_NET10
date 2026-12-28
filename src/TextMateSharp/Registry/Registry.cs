using System;
using System.Collections.Generic;
using System.IO;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Internal.Grammars.reader;
using TextMateSharp.Internal.Types;
using TextMateSharp.Themes;
using TmTheme = TextMateSharp.Themes.Theme;

namespace TextMateSharp.Registry;

public class Registry
{

    private readonly IRegistryOptions locator;
    private readonly SyncRegistry syncRegistry;

    public Registry() : this(new DefaultLocator())
    {
    }

    public Registry(IRegistryOptions locator)
    {
        this.locator = locator;
        syncRegistry = new SyncRegistry(
            TmTheme.CreateFromRawTheme(
                locator.GetDefaultTheme(), locator));
    }

    public void SetTheme(IRawTheme theme)
    {
        syncRegistry.SetTheme(
            TmTheme.CreateFromRawTheme(theme, locator));
    }

    public ICollection<string> GetColorMap()
    {
        return syncRegistry.GetColorMap();
    }

    public IGrammar? LoadGrammar(string initialScopeName)
    {
        if (string.IsNullOrEmpty(initialScopeName))
            return null;

        var remainingScopeNames = new List<string>
        {
            initialScopeName
        };

        var seenScopeNames = new List<string>
        {
            initialScopeName
        };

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
                    if (!seenScopeNames.Contains(dep))
                    {
                        seenScopeNames.Add(dep);
                        remainingScopeNames.Add(dep);
                    }
                }
            }
            catch (Exception e)
            {
                if (scopeName.Equals(initialScopeName))
                {
                    throw new TMException("Unknown location for grammar <" + initialScopeName + ">", e);
                }
            }
        }
        return GrammarForScopeName(initialScopeName);
    }

    public IGrammar? LoadGrammarFromPathSync(
        string path,
        int initialLanguage,
        Dictionary<string, int>? embeddedLanguages)
    {
        IRawGrammar rawGrammar;
        using (var stream = File.OpenRead(path))
        {
            rawGrammar = GrammarReader.ReadGrammarSync(stream);
        }
        var scopeName = rawGrammar.GetScopeName()
            ?? throw new InvalidDataException("The grammar has no scopeName.");
        var injections = locator.GetInjections(scopeName);
        syncRegistry.AddGrammar(rawGrammar, injections);
        return GrammarForScopeName(scopeName, initialLanguage, embeddedLanguages);
    }

    public IGrammar? GrammarForScopeName(string scopeName)
    {
        return GrammarForScopeName(scopeName, 0, null);
    }

    public IGrammar? GrammarForScopeName(string scopeName, int initialLanguage, Dictionary<string, int>? embeddedLanguages)
    {
        return syncRegistry.GrammarForScopeName(
            scopeName,
            initialLanguage,
            embeddedLanguages,
            null,
            null);
    }

    public Theme GetTheme()
    {
        return syncRegistry.GetTheme();
    }

    public IRegistryOptions GetLocator()
    {
        return locator;
    }
}
