using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Parser;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;
using TextMateSharp.Themes;
using Lock = System.Threading.Lock;

namespace TextMateSharp.Grammars;

/// <summary>
/// A grammar that tokenizes text. The TextMate engine is sealed inside this class; a derived class only says how the
/// grammar is defined. Register a custom grammar with <see cref="Registry.Registry.AddGrammar"/>.
/// </summary>
public abstract class Grammar : IRuleFactoryHelper
{
    private readonly GrammarContext _context;
    private readonly Lazy<IRawGrammar> _definition;
    private readonly Lazy<IRawGrammar> _initializedDefinition;
    private readonly BasicScopeAttributesProvider _basicScopeAttributesProvider;
    private readonly List<TokenTypeMatcher> _tokenTypeMatchers;
    private readonly Lock _tokenizeLock = new();
    private readonly Dictionary<RuleId, Rule> _ruleId2desc = [];
    private readonly Dictionary<string, IRawGrammar> _includedGrammars = [];
    private readonly List<LineTokenizer> _tokenizers = [];
    private RuleId? _rootId;
    private int _lastRuleId;
    private int _tokenizerDepth;
    private AttributedScopeStack? _rootScopes;
    private volatile bool _isCompiling;

    protected Grammar(string scopeName, GrammarContext context)
    {
        ArgumentException.ThrowIfNullOrEmpty(scopeName);
        ArgumentNullException.ThrowIfNull(context);

        ScopeName = scopeName;
        _context = context;
        _definition = new(CreateDefinition);
        _initializedDefinition = new(() => InitGrammar(Definition, null));
        _basicScopeAttributesProvider = new(context.InitialLanguage, context.ThemeProvider, context.EmbeddedLanguages);
        _tokenTypeMatchers = GenerateTokenTypeMatchers(context.TokenTypes);
    }

    /// <summary>
    /// Produces the definition of this grammar. Called once, when the definition is first needed.
    /// The engine needs a <see cref="Raw"/> whose scopeName equals <see cref="ScopeName"/>.
    /// </summary>
    protected abstract IRawGrammar CreateDefinition();

    /// <summary>
    /// Finds a grammar that this one includes, or null if there is none.
    /// Can be called while tokenizing, so it must not tokenize.
    /// </summary>
    protected virtual IRawGrammar? ResolveExternalGrammar(string scopeName) => _context.Repository.Lookup(scopeName);

    /// <summary>
    /// The scope names of the grammars to inject into this one, or null if there are none.
    /// Called once, while tokenizing, so it must not tokenize.
    /// </summary>
    protected virtual ICollection<string>? ResolveInjections() => _context.Repository.Injections(ScopeName);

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
            foreach (var matcher in Internal.Matcher.Matcher.CreateMatchers(selector))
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

        var matchers = Internal.Matcher.Matcher.CreateMatchers(selector);
        var ruleId = RuleFactory.GetCompiledRuleId(rule, ruleFactoryHelper, repository);

        result.AddRange(matchers.Select(matcher => new Injection(matcher.Matcher, ruleId, grammar, matcher.Priority)));
    }

    private RuleId CompileRootRule()
    {
        _isCompiling = true;
        try
        {
            // InitGrammar gave the grammar its repository and self rule
            var repository = _initializedDefinition.Value.Repository!;
            return RuleFactory.GetCompiledRuleId(repository.Self!, this, repository);
        }
        finally
        {
            _isCompiling = false;
        }
    }
    
    /// <summary>Tokenizes a line into tokens that carry their scope names.</summary>
    /// <param name="lineText">The line, with or without its line break.</param>
    /// <param name="prevState">The state the previous line ended with, or null for the first line.</param>
    /// <param name="timeLimit">When to stop early, or null for no limit.</param>
    public ITokenizeLineResult<ReadOnlySpan<ScopeToken>> TokenizeScopeTokens(
        LineText lineText, IStateStack? prevState = null, TimeSpan? timeLimit = null)
    {
        return Tokenize<ScopeToken>(lineText, prevState, false, timeLimit);
    }

    /// <summary>Tokenizes a line into tokens that carry their attributes as packed metadata.</summary>
    /// <inheritdoc cref="TokenizeScopeTokens" path="/param"/>
    public ITokenizeLineResult<ReadOnlySpan<BinaryToken>> TokenizeBinaryTokens(
        LineText lineText, IStateStack? prevState = null, TimeSpan? timeLimit = null)
    {
        return Tokenize<BinaryToken>(lineText, prevState, true, timeLimit);
    }

    private LineResult<TToken> Tokenize<TToken>(LineText lineText, IStateStack? prevState, bool emitBinaryTokens, TimeSpan? timeLimit)
        where TToken : struct, IToken
    {
        // The grammar is compiled lazily on first use, and its rules cache and mutate their
        // compiled patterns while tokenizing, so tokenizing is serialized per grammar instance.
        // This lets the same grammar be shared by several threads (e.g. several editors).
        lock (_tokenizeLock)
        {
            return TokenizeCore<TToken>(lineText, (StateStack?)prevState, emitBinaryTokens, timeLimit ?? TimeSpan.MaxValue);
        }
    }

    private LineResult<TToken> TokenizeCore<TToken>(LineText lineText, StateStack? prevState, bool emitBinaryTokens, TimeSpan timeLimit)
        where TToken : struct, IToken
    {
        var rootId = _rootId ??= CompileRootRule();

        bool isFirstLine;

        if (prevState == null || prevState.Equals(StateStack.NULL))
        {
            isFirstLine = true;
            BasicScopeAttributes rawDefaultMetadata = _basicScopeAttributesProvider.DefaultAttributes;

            var defaultTheme = rawDefaultMetadata.ThemeData[0];

            int defaultMetadata = EncodedTokenAttributes.Define(0, rawDefaultMetadata.LanguageId,
                rawDefaultMetadata.TokenType, null, defaultTheme.fontStyle, defaultTheme.foreground,
                defaultTheme.background);

            // The root rule has no name when the grammar file has no scopeName
            string rootScopeName = GetRule(rootId)?.GetName(ReadOnlyMemory<char>.Empty, null) ?? ScopeName;

            BasicScopeAttributes rawRootMetadata =
                _basicScopeAttributesProvider.GetBasicScopeAttributes(rootScopeName);
            int rootMetadata = AttributedScopeStack.MergeAttributes(defaultMetadata, null, rawRootMetadata);

            // One root scope node per grammar and attributes: the scope nodes pushed under it are reused across
            // documents (AttributedScopeStack caches its children).
            var scopeList = _rootScopes;

            if (scopeList == null || scopeList.TokenAttributes != rootMetadata ||
                !string.Equals(scopeList.ScopePath, rootScopeName, StringComparison.Ordinal))
            {
                scopeList = new AttributedScopeStack(null, rootScopeName, rootMetadata);
                _rootScopes = scopeList;
            }

            prevState = new StateStack(null, rootId, -1, -1, false, null, scopeList, scopeList);
        }
        else
        {
            isFirstLine = false;
            prevState.Reset();
        }

        // The rules need a line break at the end. The copy is a string, not an array: the scanners
        // reuse each regex's last result only for immutable (string-backed) text.
        var data = lineText.Data;
        bool hasLineBreak = data is [.., '\n'];
        ReadOnlyMemory<char> effectiveLineText =
            !hasLineBreak ? string.Concat(data, "\n").AsMemory()
            : lineText.IsEmpty ? data.ToString().AsMemory() // a line made from a span has no memory
            : lineText.Memory;

        int lineLength = effectiveLineText.Length;
        LineTokenBuilder lineTokenBuilder = new(emitBinaryTokens, _tokenTypeMatchers, _context.BalancedBracketSelectors);

        var tokenizeResult = LineTokenizer.TokenizeString(this, effectiveLineText, isFirstLine,
            0, prevState, lineTokenBuilder,
            true, timeLimit);

        var built = lineTokenBuilder.GetResult(tokenizeResult.Stack, lineLength);
        var tokens = new TToken[built.Length];
        for (var i = 0; i < tokens.Length; i++)
            tokens[i] = (TToken)built[i];

        return new LineResult<TToken>(tokens, tokenizeResult.Stack, tokenizeResult.StoppedEarly);
    }

    private sealed class LineResult<TToken>(TToken[] tokens, IStateStack endState, bool stoppedEarly)
        : ITokenizeLineResult<ReadOnlySpan<TToken>>
    {
        public ReadOnlySpan<TToken> Tokens => tokens;
        public IStateStack RuleStack => endState;
        public IStateStack EndState => endState;
        public bool StoppedEarly => stoppedEarly;
        public int StopOffset => tokens is [.., { } last] ? ((IToken)last).End : 0;
    }

    // The definition as created, before the engine adds its $self and $base rules to a copy of it
    internal IRawGrammar Definition => _definition.Value;

    // The regex patterns this grammar's scanners have parsed, shared by its rules.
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

                var grammar = _initializedDefinition.Value;

                // add injections from the current grammar
                var rawInjections = grammar.Injections;
            
                if (rawInjections != null)
                {
                    foreach (var expression in rawInjections.Keys)
                    {
                        var rule = rawInjections[expression];
                        CollectInjections(field, expression, rule, this, grammar);
                    }
                }

                // add injection grammars contributed for the current scope
                var injectionScopeNames = ResolveInjections();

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

    public string? Name => _initializedDefinition.Value.Name;

    public string ScopeName { get; }

    public Lazy<StringBuilder>? FileTypes => _initializedDefinition.Value.FileTypes;

    public bool IsCompiling => _isCompiling;

    Rule IRuleRegistry.RegisterRule(Func<RuleId, Rule> factory)
    {
        var id = new RuleId(++_lastRuleId);
        var result = factory(id);
        _ruleId2desc[id] = result;
        return result;
    }

    Rule? IRuleRegistry.GetRule(RuleId patternId) => GetRule(patternId);

    IRawGrammar? IGrammarRegistry.GetExternalGrammar(string scopeName, IRawRepository repository) =>
        GetExternalGrammar(scopeName, repository);

    internal Rule? GetRule(RuleId patternId)
    {
        _ruleId2desc.TryGetValue(patternId, out var result);
        return result;
    }

    private IRawGrammar? GetExternalGrammar(string scopeName, IRawRepository? repository = null)
    {
        if (_includedGrammars.TryGetValue(scopeName, out var value))
        {
            return value;
        }

        var rawIncludedGrammar = ResolveExternalGrammar(scopeName);

        if (rawIncludedGrammar != null)
        {
            _includedGrammars[scopeName] = InitGrammar(rawIncludedGrammar, repository?.Base);

            return _includedGrammars[scopeName];
        }
        return null;
    }

    internal void OnThemeChanged()
    {
        _basicScopeAttributesProvider.OnThemeChanged();
    }
}
