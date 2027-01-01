using System;
using System.Collections.Generic;
using TextMateSharp.Extensions;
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
    private readonly Dictionary<string, StringList> _injectionGrammars = [];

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

    public StringList ColorMap => Theme.ColorMap;

    public StringList AddGrammar(IRawGrammar grammar, StringList? injectionScopeNames)
    {
        var grammarScopeName = grammar.ScopeName
            ?? throw new ArgumentException("The grammarBase has no scopeName.", nameof(grammar));

        _rawGrammars.Add(grammarScopeName.ToString(), grammar);
        StringList includedScopes = [];
        CollectIncludedScopes(includedScopes, grammarScopeName, grammar);

        if (injectionScopeNames != null)
        {
            _injectionGrammars.Add(grammarScopeName.ToString(), injectionScopeNames);
            foreach (var scopeName in injectionScopeNames)
            {
                AddIncludedScope(scopeName, includedScopes);
            }
        }
        return includedScopes;
    }

    // Registers a grammarBase that is not made from a file. Returns the scopes that it includes.
    internal StringList AddGrammar(GrammarBase grammarBase, StringList? injectionScopeNames)
    {
        var definition = grammarBase.Definition;

        if (definition.ScopeName is not { } scopeName || !scopeName.ContentEquals(grammarBase.ScopeName))
        {
            throw new ArgumentException(
                $"The definition's scopeName '{definition.ScopeName}' is not the grammarBase's '{grammarBase.ScopeName}'.", nameof(grammarBase));
        }

        var includedScopes = AddGrammar(definition, injectionScopeNames);
        _grammars.Add(grammarBase.ScopeName.ToString(), grammarBase);
        return includedScopes;
    }

    public IRawGrammar? Lookup(ReadOnlyMemory<char> scopeName)
    {
        _rawGrammars.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(scopeName.Span, out var result);
        return result;
    }

    public StringList? Injections(ReadOnlyMemory<char> targetScope)
    {
        _injectionGrammars.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(targetScope.Span, out var result);
        return result;
    }

    public ThemeTrieElementRule Defaults => Theme.Defaults;

    public List<ThemeTrieElementRule> ThemeMatch(StringList scopeNames)
    {
        return Theme.Match(scopeNames);
    }

    public GrammarBase? GrammarForScopeName(
        ReadOnlyMemory<char> scopeName,
        int initialLanguage,
        Dictionary<string, int>? embeddedLanguages,
        Dictionary<string, int>? tokenTypes,
        BalancedBracketSelectors? balancedBracketSelectors)
    {
        if (!_grammars.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(scopeName.Span, out var value))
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

            _grammars.Add(scopeName.ToString(), value);
        }
        return value;
    }

    private static void CollectIncludedScopes(StringList result, ReadOnlyMemory<char> ownScopeName, IRawGrammar grammar)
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
        var ownIndex = result.IndexOfContent(ownScopeName);
        if (ownIndex >= 0)
            result.RemoveAt(ownIndex);
    }

    private static void ExtractIncludedScopesInPatterns(StringList result, ICollection<IRawRule> patterns)
    {
        foreach (var pattern in patterns)
        {
            var p = pattern.Patterns;
            if (p != null)
            {
                ExtractIncludedScopesInPatterns(result, p);
            }

            if (pattern.Include is not { } include)
            {
                continue;
            }

            if (include.Span is "$base" or "$self")
            {
                // Special includes that can be resolved locally in this grammarBase
                continue;
            }

            if (include.Span[0] == '#')
            {
                // Local include from this grammarBase
                continue;
            }

            var sharpIndex = include.Span.IndexOf('#');
            if (sharpIndex >= 0)
            {
                AddIncludedScope(include.SliceAtIndexes(0, sharpIndex), result);
            }
            else
            {
                AddIncludedScope(include, result);
            }
        }
    }

    private static void AddIncludedScope(ReadOnlyMemory<char> scopeName, StringList includedScopes)
    {
        if (!includedScopes.ContainsContent(scopeName))
        {
            includedScopes.Add(scopeName);
        }
    }

    private static void ExtractIncludedScopesInRepository(
        StringList result,
        IRawRepository repository)
    {
        if (repository is not Raw)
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
