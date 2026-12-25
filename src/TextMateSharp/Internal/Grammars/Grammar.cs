using System;
using System.Collections.Generic;
using System.Threading;
using TextMateSharp.Grammar;
using TextMateSharp.Internal.Grammars.parser;
using TextMateSharp.Internal.Matcher;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

public sealed class Grammar(
    string scopeName,
    IRawGrammar grammar,
    int initialLanguage,
    Dictionary<string, int> embeddedLanguages,
    Dictionary<string, int> tokenTypes,
    BalancedBracketSelectors balancedBracketSelectors,
    IGrammarRepository grammarRepository,
    IThemeProvider themeProvider)
    : IGrammar, IRuleFactoryHelper
{
    private readonly string _rootScopeName = scopeName;
    private RuleId? _rootId;
    private int _lastRuleId;
    private volatile bool _isCompiling;
    private readonly Lock _tokenizeLock = new();
    private readonly Dictionary<RuleId, Rule> _ruleId2desc = [];
    private readonly Dictionary<string, IRawGrammar> _includedGrammars = new();
    private readonly IGrammarRepository _grammarRepository = grammarRepository;
    private readonly IRawGrammar _rawGrammar = InitGrammar(grammar, null!);
    private List<Injection>? _injections;
    private readonly BasicScopeAttributesProvider _basicScopeAttributesProvider = new(initialLanguage, themeProvider, embeddedLanguages);
    private readonly List<TokenTypeMatcher> _tokenTypeMatchers = GenerateTokenTypeMatchers(tokenTypes);

    // The regex patterns this grammar's scanners have parsed, shared by its rules.
    internal OnigPatternCache PatternCache { get; } = new();

    public void OnDidChangeTheme()
    {
        _basicScopeAttributesProvider.OnDidChangeTheme();
    }

    internal BasicScopeAttributes GetMetadataForScope(string scope)
    {
        return _basicScopeAttributesProvider.GetBasicScopeAttributes(scope);
    }

    public bool IsCompiling => _isCompiling;

    internal List<Injection> GetInjections()
    {
        if (_injections == null)
        {
            _injections = new List<Injection>();

            var grammarRepository = new GrammarRepository(this);
            var scopeName = _rootScopeName;
            var grammar = grammarRepository.Lookup(scopeName);

            if (grammar != null)
            {
                // add injections from the current grammar
                Dictionary<string, IRawRule> rawInjections = grammar.GetInjections();
                if (rawInjections != null)
                {
                    foreach (string expression in rawInjections.Keys)
                    {
                        IRawRule rule = rawInjections[expression];
                        CollectInjections(_injections, expression, rule, this, grammar);
                    }
                }
            }

            // add injection grammars contributed for the current scope
            var injectionScopeNames = _grammarRepository.Injections(scopeName);

            if (injectionScopeNames != null)
            {
                foreach (string injectionScopeName in injectionScopeNames)
                {
                    IRawGrammar injectionGrammar = GetExternalGrammar(injectionScopeName);
                    if (injectionGrammar != null)
                    {
                        string selector = injectionGrammar.GetInjectionSelector();
                        if (selector != null)
                        {
                            CollectInjections(
                                _injections,
                                selector,
                                (IRawRule)injectionGrammar,
                                this,
                                injectionGrammar);
                        }
                    }
                }
            }

            // sort by priority
            _injections.Sort((i1, i2) =>
            {
                return i1.Priority - i2.Priority;
            });
        }

        return _injections;
    }

    private static void CollectInjections(List<Injection> result, string selector, IRawRule rule,
        IRuleFactoryHelper ruleFactoryHelper, IRawGrammar grammar)
    {
        var matchers = Matcher.Matcher.CreateMatchers(selector);
        RuleId ruleId = RuleFactory.GetCompiledRuleId(rule, ruleFactoryHelper, grammar.GetRepository());

        foreach (MatcherWithPriority<List<string>> matcher in matchers)
        {
            result.Add(new Injection(
                matcher.Matcher,
                ruleId,
                grammar,
                matcher.Priority));
        }
    }

    public Rule RegisterRule(Func<RuleId, Rule> factory)
    {
        RuleId id = RuleId.Of(++_lastRuleId);
        Rule result = factory(id);
        _ruleId2desc[id] = result;
        return result;
    }

    public Rule GetRule(RuleId patternId)
    {
        Rule result;
        _ruleId2desc.TryGetValue(patternId, out result);
        return result;
    }

    public IRawGrammar GetExternalGrammar(string scopeName)
    {
        return GetExternalGrammar(scopeName, null);
    }

    public IRawGrammar GetExternalGrammar(string scopeName, IRawRepository repository)
    {
        if (_includedGrammars.TryGetValue(scopeName, out IRawGrammar value))
        {
            return value;
        }

        if (_grammarRepository != null)
        {
            IRawGrammar rawIncludedGrammar = _grammarRepository.Lookup(scopeName);
            if (rawIncludedGrammar != null)
            {
                _includedGrammars[scopeName] =
                    InitGrammar(rawIncludedGrammar, repository != null ? repository.GetBase() : null);
                return _includedGrammars[scopeName];
            }
        }
        return null;
    }

    private static IRawGrammar InitGrammar(IRawGrammar grammar, IRawRule ruleBase)
    {
        grammar = grammar.Clone();
        if (grammar.GetRepository() == null)
        {
            ((Raw)grammar).SetRepository(new Raw());
        }
        Raw self = new Raw();
        self.SetPatterns(grammar.GetPatterns());
        self.SetName(grammar.GetScopeName());
        grammar.GetRepository().SetSelf(self);
        if (ruleBase != null)
        {
            grammar.GetRepository().SetBase(ruleBase);
        }
        else
        {
            grammar.GetRepository().SetBase(grammar.GetRepository().GetSelf());
        }
        return grammar;
    }

    private IRawGrammar Clone(IRawGrammar grammar)
    {
        return (IRawGrammar)((Raw)grammar).Clone();
    }

    public ITokenizeLineResult TokenizeLine(LineText lineText)
    {
        return TokenizeLine(lineText, null, TimeSpan.MaxValue);
    }

    public ITokenizeLineResult TokenizeLine(LineText lineText, IStateStack prevState, TimeSpan timeLimit)
    {
        return (ITokenizeLineResult)Tokenize(lineText.Memory, (StateStack)prevState, false, timeLimit);
    }

    public ITokenizeLineResult2 TokenizeLine2(LineText lineText)
    {
        return TokenizeLine2(lineText, null, TimeSpan.MaxValue);
    }

    public ITokenizeLineResult2 TokenizeLine2(LineText lineText, IStateStack prevState, TimeSpan timeLimit)
    {
        return (ITokenizeLineResult2)Tokenize(lineText.Memory, (StateStack)prevState, true, timeLimit);
    }

    private AttributedScopeStack _rootScopes;

    // Line tokenizers by nesting depth (capture retokenization nests), reused for every line: tokenizing is
    // serialized per grammar.
    private readonly List<LineTokenizer> _tokenizers = new();
    private int _tokenizerDepth;

    internal LineTokenizer EnterTokenizer()
    {
        if (_tokenizerDepth == _tokenizers.Count)
        {
            _tokenizers.Add(new LineTokenizer());
        }

        return _tokenizers[_tokenizerDepth++];
    }

    internal void ExitTokenizer() => _tokenizerDepth--;

    private object Tokenize(ReadOnlyMemory<char> lineText, StateStack prevState, bool emitBinaryTokens, TimeSpan timeLimit)
    {
        // The grammar is compiled lazily on first use, and its rules cache and mutate their
        // compiled patterns while tokenizing, so tokenizing is serialized per grammar instance.
        // This lets the same grammar be shared by several threads (e.g. several editors).
        lock (_tokenizeLock)
        {
            return TokenizeCore(lineText, prevState, emitBinaryTokens, timeLimit);
        }
    }

    private object TokenizeCore(ReadOnlyMemory<char> lineText, StateStack prevState, bool emitBinaryTokens, TimeSpan timeLimit)
    {
        if (_rootId == null)
        {
            GenerateRootId();
        }

        bool isFirstLine;
        if (prevState == null || prevState.Equals(StateStack.NULL))
        {
            isFirstLine = true;
            BasicScopeAttributes rawDefaultMetadata = _basicScopeAttributesProvider.GetDefaultAttributes();
            ThemeTrieElementRule defaultTheme = rawDefaultMetadata.ThemeData[0];
            int defaultMetadata = EncodedTokenAttributes.Set(0, rawDefaultMetadata.LanguageId,
                rawDefaultMetadata.TokenType, null, defaultTheme.fontStyle, defaultTheme.foreground,
                defaultTheme.background);

            string rootScopeName = GetRule(_rootId)?.GetName(ReadOnlyMemory<char>.Empty, null);
            if (rootScopeName == null)
                return null;
            BasicScopeAttributes rawRootMetadata = _basicScopeAttributesProvider.GetBasicScopeAttributes(rootScopeName);
            int rootMetadata = AttributedScopeStack.MergeAttributes(defaultMetadata, null, rawRootMetadata);

            // One root scope node per grammar and attributes: the scope nodes pushed under it are reused across
            // documents (AttributedScopeStack caches its children).
            AttributedScopeStack scopeList = _rootScopes;
            if (scopeList == null || scopeList.TokenAttributes != rootMetadata || !string.Equals(scopeList.ScopePath, rootScopeName, StringComparison.Ordinal))
            {
                scopeList = new AttributedScopeStack(null, rootScopeName, rootMetadata);
                _rootScopes = scopeList;
            }

            prevState = new StateStack(null, _rootId, -1, -1, false, null, scopeList, scopeList);
        }
        else
        {
            isFirstLine = false;
            prevState.Reset();
        }

        // Check if we need to append newline

        ReadOnlyMemory<char> effectiveLineText;
        if (lineText.Length == 0 || lineText.Span[lineText.Length - 1] != '\n')
        {
            // Only add \n if the passed lineText didn't have it. The copy is a string, not an array: the scanners
            // reuse each regex's last result only for immutable (string-backed) text.
#if NETSTANDARD2_0
            effectiveLineText = (lineText.ToString() + "\n").AsMemory();
#else
                effectiveLineText = string.Concat(lineText.Span, "\n".AsSpan()).AsMemory();
#endif
        }
        else
        {
            effectiveLineText = lineText;
        }

        int lineLength = effectiveLineText.Length;
        LineTokens lineTokens = new LineTokens(emitBinaryTokens, _tokenTypeMatchers,
            balancedBracketSelectors);
        TokenizeStringResult tokenizeResult = LineTokenizer.TokenizeString(this, effectiveLineText, isFirstLine, 0,
            prevState,
            lineTokens, true, timeLimit);

        if (emitBinaryTokens)
        {
            return new TokenizeLineResult2(lineTokens.GetBinaryResult(tokenizeResult.Stack, lineLength),
                tokenizeResult.Stack, tokenizeResult.StoppedEarly);
        }

        return new TokenizeLineResult(lineTokens.GetResult(tokenizeResult.Stack, lineLength),
            tokenizeResult.Stack, tokenizeResult.StoppedEarly);
    }

    private void GenerateRootId()
    {
        _isCompiling = true;
        try
        {
            _rootId = RuleFactory.GetCompiledRuleId(_rawGrammar.GetRepository().GetSelf(), this,
                _rawGrammar.GetRepository());
        }
        finally
        {
            _isCompiling = false;
        }
    }

    private static List<TokenTypeMatcher> GenerateTokenTypeMatchers(Dictionary<string, int> tokenTypes)
    {
        if (tokenTypes == null)
            return new List<TokenTypeMatcher>();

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

    public string GetName()
    {
        return _rawGrammar.GetName();
    }

    public string GetScopeName()
    {
        return _rootScopeName;
    }

    public ICollection<string> GetFileTypes()
    {
        return _rawGrammar.GetFileTypes();
    }

    private class GrammarRepository : IGrammarRepository
    {
        private readonly Grammar _grammar;
        internal GrammarRepository(Grammar grammar)
        {
            _grammar = grammar;
        }

        public IRawGrammar Lookup(string scopeName)
        {
            if (scopeName.Equals(_grammar._rootScopeName))
            {
                return _grammar._rawGrammar;
            }

            return _grammar.GetExternalGrammar(scopeName, null);
        }

        public ICollection<string> Injections(string targetScope)
        {
            return _grammar._grammarRepository.Injections(targetScope);
        }
    }
}