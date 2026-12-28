using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars.Parser;
using TextMateSharp.Internal.Types;
using TextMateSharp.Internal.Utils;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

public class SyncRegistry : IGrammarRepository, IThemeProvider
{
    private readonly Dictionary<string, IGrammar> _grammars;
    private readonly Dictionary<string, IRawGrammar> _rawGrammars;
    private readonly Dictionary<string, ICollection<string>> _injectionGrammars;
    private Theme _theme;

    public SyncRegistry(Theme theme)
    {
        _theme = theme;
        _grammars = [];
        _rawGrammars = [];
        _injectionGrammars = [];
    }

    public Theme GetTheme()
    {
        return _theme;
    }

    public void SetTheme(Theme theme)
    {
        _theme = theme;

        foreach (var grammar in _grammars.Values)
            ((Grammar)grammar).OnDidChangeTheme();

    }

    public ICollection<string> GetColorMap()
    {
        return _theme.GetColorMap();
    }

    public ICollection<string> AddGrammar(IRawGrammar grammar, ICollection<string>? injectionScopeNames)
    {
        var grammarScopeName = grammar.GetScopeName()
            ?? throw new ArgumentException("The grammar has no scopeName.", nameof(grammar));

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

    public ThemeTrieElementRule GetDefaults()
    {
        return _theme.GetDefaults();
    }

    public List<ThemeTrieElementRule> ThemeMatch(IList<string> scopeNames)
    {
        return _theme.Match(scopeNames);
    }

    public IGrammar? GrammarForScopeName(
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

            value = new Grammar(
                scopeName,
                rawGrammar,
                initialLanguage,
                embeddedLanguages,
                tokenTypes,
                balancedBracketSelectors,
                this, this);

            _grammars.Add(scopeName, value);
        }
        return value;
    }

    private static void CollectIncludedScopes(ICollection<string> result, string ownScopeName, IRawGrammar grammar)
    {
        var patterns = grammar.GetPatterns();
        if (patterns != null /* && Array.isArray(grammar.patterns) */)
        {
            ExtractIncludedScopesInPatterns(result, patterns);
        }

        var repository = grammar.GetRepository();
        if (repository != null)
        {
            ExtractIncludedScopesInRepository(result, repository);
        }

        // remove references to own scope (avoid recursion)
        result.Remove(ownScopeName);
    }

    private static void ExtractIncludedScopesInPatterns(ICollection<string> result, ICollection<IRawRule> patterns)
    {
        foreach (var pattern in patterns)
        {
            var p = pattern.GetPatterns();
            if (p != null)
            {
                ExtractIncludedScopesInPatterns(result, p);
            }

            var include = pattern.GetInclude();
            if (include == null)
            {
                continue;
            }

            if (include.Equals("$base") || include.Equals("$self"))
            {
                // Special includes that can be resolved locally in this grammar
                continue;
            }

            if (include[0] == '#')
            {
                // Local include from this grammar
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

            var patterns = rule.GetPatterns();
            var repositoryRule = rule.GetRepository();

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
