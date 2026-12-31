using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Parser;
using TextMateSharp.Internal.Types;
using TextMateSharp.Internal.Utils;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

public class SyncRegistry(Theme theme) : IGrammarRepository, IThemeProvider
{
    private readonly Dictionary<string, GrammarBase> _grammars = [];
    private readonly Dictionary<string, IRawGrammar> _rawGrammars = [];
    private readonly Dictionary<string, ICollection<string>> _injectionGrammars = [];

    public Theme Theme
    {
        get;
        set
        {
            field = value;

            foreach (var grammar in _grammars.Values)
                grammar.OnThemeChanged();
        }
    } = theme;

    public ICollection<string> ColorMap => Theme.ColorMap;

    public ICollection<string> AddGrammar(IRawGrammar grammar, ICollection<string>? injectionScopeNames)
    {
        var grammarScopeName = grammar.ScopeName
            ?? throw new ArgumentException("The grammarBase has no scopeName.", nameof(grammar));

        _rawGrammars.Add(grammarScopeName, grammar);
        ICollection<string> includedScopes = [];
        CollectIncludedScopes(includedScopes, grammarScopeName, grammar);

        if (injectionScopeNames != null)
        {
            _injectionGrammars.Add(grammarScopeName, injectionScopeNames);
            foreach (var scopeName in injectionScopeNames)
            {
                AddIncludedScope(scopeName, includedScopes);
            }
        }
        return includedScopes;
    }

    // Registers a grammarBase that is not made from a file. Returns the scopes that it includes.
    internal ICollection<string> AddGrammar(GrammarBase grammarBase, ICollection<string>? injectionScopeNames)
    {
        var definition = grammarBase.Definition;

        if (definition.ScopeName != grammarBase.ScopeName)
        {
            throw new ArgumentException(
                $"The definition's scopeName '{definition.ScopeName}' is not the grammarBase's '{grammarBase.ScopeName}'.", nameof(grammarBase));
        }

        var includedScopes = AddGrammar(definition, injectionScopeNames);
        _grammars.Add(grammarBase.ScopeName, grammarBase);
        return includedScopes;
    }

    public IRawGrammar? Lookup(string scopeName)
    {
        _rawGrammars.TryGetValue(scopeName, out var result);
        return result;
    }

    public ICollection<string>? Injections(string targetScope)
    {
        _injectionGrammars.TryGetValue(targetScope, out var result);
        return result;
    }

    public ThemeTrieElementRule Defaults => Theme.Defaults;

    public List<ThemeTrieElementRule> ThemeMatch(IList<string> scopeNames)
    {
        return Theme.Match(scopeNames);
    }

    public GrammarBase? GrammarForScopeName(
        string scopeName,
        int initialLanguage,
        Dictionary<string, int>? embeddedLanguages,
        Dictionary<string, int>? tokenTypes,
        BalancedBracketSelectors? balancedBracketSelectors)
    {
        if (!_grammars.TryGetValue(scopeName, out var value))
        {
            var rawGrammar = Lookup(scopeName);

            if (rawGrammar == null)
            {
                return null;
            }

            value = new TextMateGrammarBase(scopeName, rawGrammar, new GrammarContext(this, this)
            {
                InitialLanguage = initialLanguage,
                EmbeddedLanguages = embeddedLanguages,
                TokenTypes = tokenTypes,
                BalancedBracketSelectors = balancedBracketSelectors
            });

            _grammars.Add(scopeName, value);
        }
        return value;
    }

    private static void CollectIncludedScopes(ICollection<string> result, string ownScopeName, IRawGrammar grammar)
    {
        var patterns = grammar.Patterns;
        if (patterns != null /* && Array.isArray(grammarBase.patterns) */)
        {
            ExtractIncludedScopesInPatterns(result, patterns);
        }

        var repository = grammar.Repository;
        if (repository != null)
        {
            ExtractIncludedScopesInRepository(result, repository);
        }

        // remove references to own Scope (avoid recursion)
        result.Remove(ownScopeName);
    }

    private static void ExtractIncludedScopesInPatterns(ICollection<string> result, ICollection<IRawRule> patterns)
    {
        foreach (var pattern in patterns)
        {
            var p = pattern.Patterns;
            if (p != null)
            {
                ExtractIncludedScopesInPatterns(result, p);
            }

            var include = pattern.Include;
            if (include == null)
            {
                continue;
            }

            if (include.Equals("$base") || include.Equals("$self"))
            {
                // Special includes that can be resolved locally in this grammarBase
                continue;
            }

            if (include[0] == '#')
            {
                // Local include from this grammarBase
                continue;
            }

            var sharpIndex = include.IndexOf('#');
            if (sharpIndex >= 0)
            {
                AddIncludedScope(include.SubstringAtIndexes(0, sharpIndex), result);
            }
            else
            {
                AddIncludedScope(include, result);
            }
        }
    }

    private static void AddIncludedScope(string scopeName, ICollection<string> includedScopes)
    {
        if (!includedScopes.Contains(scopeName))
        {
            includedScopes.Add(scopeName);
        }
    }

    private static void ExtractIncludedScopesInRepository(
        ICollection<string> result,
        IRawRepository repository)
    {
        if (!(repository is Raw))
        {
            return;
        }

        Raw rawRepository = (Raw)repository;
        foreach (string key in rawRepository.Keys)
        {
            var rule = (IRawRule)rawRepository[key]!;

            var patterns = rule.Patterns;
            var repositoryRule = rule.Repository;

            if (patterns != null)
            {
                ExtractIncludedScopesInPatterns(result, patterns);
            }
            if (repositoryRule != null)
            {
                ExtractIncludedScopesInRepository(result, repositoryRule);
            }
        }
    }
}
