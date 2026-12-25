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

    public IGrammar LoadGrammar(string initialScopeName)
    {
        if (string.IsNullOrEmpty(initialScopeName))
            return null;

        List<string> remainingScopeNames = new List<string>();
        remainingScopeNames.Add(initialScopeName);

        List<string> seenScopeNames = new List<string>();
        seenScopeNames.Add(initialScopeName);

        while (remainingScopeNames.Count > 0)
        {
            string scopeName = remainingScopeNames[0];
            remainingScopeNames.RemoveAt(0); // shift();

            if (syncRegistry.Lookup(scopeName) != null)
            {
                continue;
            }

            try
            {
                IRawGrammar grammar = locator.GetGrammar(scopeName);

                if (grammar == null)
                    continue;

                ICollection<string> injections = locator.GetInjections(scopeName);

                ICollection<string> deps = syncRegistry.AddGrammar(grammar, injections);
                foreach (string dep in deps)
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

    public IGrammar LoadGrammarFromPathSync(
        string path,
        int initialLanguage,
        Dictionary<string, int> embeddedLanguages)
    {
        IRawGrammar rawGrammar = null;
        using (FileStream stream = File.OpenRead(path))
        {
            rawGrammar = GrammarReader.ReadGrammarSync(stream);
        }
        ICollection<string> injections = locator.GetInjections(rawGrammar.GetScopeName());
        syncRegistry.AddGrammar(rawGrammar, injections);
        return GrammarForScopeName(rawGrammar.GetScopeName(), initialLanguage, embeddedLanguages);
    }

    public IGrammar GrammarForScopeName(string scopeName)
    {
        return GrammarForScopeName(scopeName, 0, null);
    }

    public IGrammar GrammarForScopeName(string scopeName, int initialLanguage, Dictionary<string, int> embeddedLanguages)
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