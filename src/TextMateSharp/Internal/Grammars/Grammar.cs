using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Parser;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;
using TextMateSharp.Themes;
using Lock = System.Threading.Lock;

namespace TextMateSharp.Internal.Grammars;

public sealed class Grammar(
    string scopeName,
    IRawGrammar grammar,
    int initialLanguage,
    Dictionary<string, int>? embeddedLanguages,
    Dictionary<string, int>? tokenTypes,
    BalancedBracketSelectors? balancedBracketSelectors,
    IGrammarRepository grammarRepository,
    IThemeProvider themeProvider)
    : IGrammar, IRuleFactoryHelper
{
    private class GrammarRepository : IGrammarRepository
    {
        private readonly Grammar _grammar;

        internal GrammarRepository(Grammar grammar)
        {
            _grammar = grammar;
        }

        public IRawGrammar? Lookup(string scopeName)
        {
            return scopeName.Equals(_grammar.ScopeName) ?
                    _grammar._rawGrammar :
                        _grammar.GetExternalGrammar(scopeName);
        }

        public ICollection<string>? Injections(string targetScope)
        {
            return _grammar._grammarRepository.Injections(targetScope);
        }
    }
    
    private readonly Lock _tokenizeLock = new();
    private readonly Dictionary<RuleId, Rule> _ruleId2desc = [];
    private readonly Dictionary<string, IRawGrammar> _includedGrammars = [];
    private readonly IGrammarRepository _grammarRepository = grammarRepository;
    private readonly IRawGrammar _rawGrammar = InitGrammar(grammar, null);
    private readonly BasicScopeAttributesProvider _basicScopeAttributesProvider = new(initialLanguage, themeProvider, embeddedLanguages);
    private readonly List<TokenTypeMatcher> _tokenTypeMatchers = GenerateTokenTypeMatchers(tokenTypes);
    private readonly List<LineTokenizer> _tokenizers = [];
    private RuleId? _rootId;
    private int _lastRuleId;
    private int _tokenizerDepth;
    private AttributedScopeStack? _rootScopes;

    private static IRawGrammar InitGrammar(IRawGrammar grammar, IRawRule? ruleBase)
    {
        grammar = grammar.Clone();
        var repo = grammar.Repository;

        if (repo == null)
        {
            repo = new Raw();
            ((Raw)grammar).Repository = repo;
        }

        Raw self = [];

        // A grammar file may leave either out: the self rule then has none, too
        if (grammar.Patterns is { } patterns)
            self.Patterns = patterns;
        if (grammar.ScopeName is { } name)
            self.Name = name;

        repo.Self = self;
        repo.Base = ruleBase ?? self;
        return grammar;
    }

    private static List<TokenTypeMatcher> GenerateTokenTypeMatchers(Dictionary<string, int>? tokenTypes)
    {
        if (tokenTypes == null)
            return [];

        var result = new List<TokenTypeMatcher>(tokenTypes.Keys.Count);
        foreach (var selector in tokenTypes.Keys)
        {
            foreach (var matcher in Matcher.Matcher.CreateMatchers(selector))
            {
                result.Add(new TokenTypeMatcher(tokenTypes[selector], matcher.Matcher));
            }
        }

        return result;
    }

    private static void CollectInjections(List<Injection> result, string selector, IRawRule rule, IRuleFactoryHelper ruleFactoryHelper, IRawGrammar grammar)
    {
        var repository = grammar.Repository;

        if (repository is null)
            return;

        var matchers = Matcher.Matcher.CreateMatchers(selector);
        var ruleId = RuleFactory.GetCompiledRuleId(rule, ruleFactoryHelper, repository);

        result.AddRange(matchers.Select(matcher => new Injection(matcher.Matcher, ruleId, grammar, matcher.Priority)));
    }
    // The regex patterns this grammar's scanners have parsed, shared by its rules.

    private RuleId CompileRootRule()
    {
        IsCompiling = true;
        try
        {
            // InitGrammar gave the grammar its repository and self rule
            var repository = _rawGrammar.Repository!;
            return RuleFactory.GetCompiledRuleId(repository.Self!, this, repository);
        }
        finally
        {
            IsCompiling = false;
        }
    }
    
    internal OnigPatternCache PatternCache { get; } = new();

    internal BasicScopeAttributes GetMetadataForScope(string scope)
    {
        return _basicScopeAttributesProvider.GetBasicScopeAttributes(scope);
    }

    internal List<Injection> Injections
    {
        get
        {
            if (field is null)
            {
                field = [];

                var grammarRepository = new GrammarRepository(this);
                var grammar = grammarRepository.Lookup(ScopeName);
                ArgumentException.ThrowIfNullOrEmpty(nameof(grammar));
            
                // add injections from the current grammar
                var rawInjections = grammar?.Injections;
            
                if (rawInjections != null)
                {
                    foreach (var expression in rawInjections.Keys)
                    {
                        var rule = rawInjections[expression];
                        CollectInjections(field, expression, rule, this, grammar!);
                    }
                }

                // add injection grammars contributed for the current scope
                var injectionScopeNames = _grammarRepository.Injections(ScopeName);

                if (injectionScopeNames != null)
                {
                    foreach (var injectionScopeName in injectionScopeNames)
                    {
                        var injectionGrammar = GetExternalGrammar(injectionScopeName);

                        if (injectionGrammar?.InjectionSelector is { } selector)
                        {
                            CollectInjections(
                                field,
                                selector,
                                (IRawRule)injectionGrammar,
                                this,
                                injectionGrammar);
                        }
                    }
                }

                // sort by priority
                field.Sort((i1, i2) => i1.Priority - i2.Priority);
            }

            return field;
        }
    }

    internal LineTokenizer EnterTokenizer()
    {
        if (_tokenizerDepth == _tokenizers.Count)
        {
            _tokenizers.Add(new LineTokenizer());
        }

        return _tokenizers[_tokenizerDepth++];
    }

    internal void ExitTokenizer() => _tokenizerDepth--;

    public string? Name => _rawGrammar.Name;

    public string ScopeName { get; } = scopeName;

    public Lazy<StringBuilder>? FileTypes => _rawGrammar.FileTypes;

    public bool IsCompiling { get; private set; }

    public Rule RegisterRule(Func<RuleId, Rule> factory)
    {
        var id = new RuleId(++_lastRuleId);
        var result = factory(id);
        _ruleId2desc[id] = result;
        return result;
    }

    public Rule? GetRule(RuleId patternId)
    {
        _ruleId2desc.TryGetValue(patternId, out var result);
        return result;
    }

    public IRawGrammar? GetExternalGrammar(string scopeName, IRawRepository? repository = null)
    {
        if (_includedGrammars.TryGetValue(scopeName, out var value))
        {
            return value;
        }

        var rawIncludedGrammar = _grammarRepository.Lookup(scopeName);

        if (rawIncludedGrammar != null)
        {
            _includedGrammars[scopeName] = InitGrammar(rawIncludedGrammar, repository?.Base);

            return _includedGrammars[scopeName];
        }
        return null;
    }

    public void OnThemeChanged()
    {
        _basicScopeAttributesProvider.OnThemeChanged();
    }
}
