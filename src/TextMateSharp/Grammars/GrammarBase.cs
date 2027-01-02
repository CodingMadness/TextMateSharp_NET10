using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DotNext.Threading;
using TextMateSharp.Extensions;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Parser;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Grammars;

/// <summary>
/// A grammarBase that tokenizes text. The TextMate engine is sealed inside this class; a derived class only says how the
/// grammarBase is defined. Register a custom grammarBase with <see cref="Registry.Registry.AddGrammar"/>.
/// </summary>
public abstract class GrammarBase : IRuleFactoryHelper
{
    private readonly GrammarContext _context;
    private readonly Lazy<IRawGrammar> _definition;
    private readonly Lazy<IRawGrammar> _initializedDefinition;
    private readonly BasicScopeAttributesProvider _basicScopeAttributesProvider;
    private readonly IList<TokenTypeMatcher> _tokenTypeMatchers;
    private readonly System.Threading.Lock _tokenizeLock = new();
    private readonly Dictionary<RuleId, Rule> _ruleId2desc = [];
    private readonly Dictionary<string, IRawGrammar> _includedGrammars = [];
    private readonly List<LineTokenizer> _tokenizers = [];
    private Atomic<bool> _isCompiling;
    private int _lastRuleId;
    private int _tokenizerDepth;
    private RuleId? _rootId;
    private AttributedScopeStack? _rootScopes;

    protected GrammarBase(string? scopeName, GrammarContext context)
    {
        if (string.IsNullOrWhiteSpace(scopeName))
            throw new ArgumentNullException(nameof(scopeName));

        ArgumentNullException.ThrowIfNull(context);

        ScopeName = scopeName;
        _context = context;
        _definition = new(CreateDefinition);
        _initializedDefinition = new(() => InitGrammar(Definition, null));
        _basicScopeAttributesProvider = new(context.InitialLanguage, context.ThemeProvider, context.EmbeddedLanguages);
        _tokenTypeMatchers = GenerateTokenTypeMatchers(context.TokenTypes);
    }

    /// <summary>
    /// Produces the definition of this grammarBase. Called once, when the definition is first needed.
    /// The engine needs a <see cref="Raw"/> whose scopeName equals <see cref="ScopeName"/>.
    /// </summary>
    protected abstract IRawGrammar CreateDefinition();

    /// <summary>
    /// Finds a grammarBase that this one includes, or null if there is none.
    /// Can be called while tokenizing, so it must not tokenize.
    /// </summary>
    protected virtual IRawGrammar? ResolveExternalGrammar(ReadOnlyMemory<char> scopeName) => _context.Repository.Lookup(scopeName);

    /// <summary>
    /// The Scope names of the grammars to inject into this one, or null if there are none.
    /// Called once, while tokenizing, so it must not tokenize.
    /// </summary>
    protected virtual StringList? ResolveInjections() => _context.Repository.Injections(ScopeName.AsMemory());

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

        // A grammarBase file may leave either out: the self rule then has none, too
        if (grammar.Patterns is { } patterns)
            self.Patterns = patterns;
        if (grammar.ScopeName is { } name)
            self.Name = name;

        repo.Self = self;
        repo.Base = ruleBase ?? self;
        return grammar;
    }

    private static IList<TokenTypeMatcher> GenerateTokenTypeMatchers(IDictionary<string, int>? tokenTypes)
    {
        if (tokenTypes == null)
            return [];

        List<TokenTypeMatcher> result =
        [
            .. from selector in tokenTypes.Keys
            from matcher in Internal.Matcher.Matcher.CreateMatchers(selector.AsMemory())
            select new TokenTypeMatcher(tokenTypes[selector], matcher.Matcher)
        ];

        return result;
    }

    private static void CollectInjections(IList<Injection> result, ReadOnlyMemory<char> selector, IRawRule rule,
        IRuleFactoryHelper ruleFactoryHelper, IRawGrammar grammar)
    {
        var repository = grammar.Repository;

        if (repository is null)
            return;

        var matchers = Internal.Matcher.Matcher.CreateMatchers(selector);
        var ruleId = RuleFactory.GetCompiledRuleId(rule, ruleFactoryHelper, repository);

        var matches = matchers.Select(matcher => new Injection(matcher.Priority, ruleId, grammar, matcher.Matcher));

        foreach (var match in matches)
        {
            result.Add(match);
        }
    }

    private RuleId? CompileRootRule()
    {
        _isCompiling.Write(true);

        try
        {
            // InitGrammar gave the grammarBase its repository and self rule
            var repository = _initializedDefinition.Value.Repository!;
            return RuleFactory.GetCompiledRuleId(repository.Self!, this, repository);
        }
        finally
        {
            _isCompiling.Write(false);
        }
    }

    /// <summary>Tokenizes a line into tokens that carry their Scope names.</summary>
    /// <param name="lineText">The line, with or without its line break.</param>
    /// <param name="prevState">The state the previous line ended with, or null for the first line.</param>
    /// <param name="timeLimit">When to stop early, or null for no limit.</param>
    public TokenizationResult<ScopeToken>? TokenizeScopeTokens(
        LineText lineText, IStateStack? prevState = null, TimeSpan? timeLimit = null)
    {
        // return Tokenize<ScopeToken>(lineText, prevState, false, timeLimit);
        lock (_tokenizeLock)
        {
            return TokenizeCore<ScopeToken>(lineText, (StateStack?)prevState, false, timeLimit ?? TimeSpan.MaxValue);
        }
    }

    /// <summary>Tokenizes a line into tokens that carry their attributes as packed metadata.</summary>
    /// <inheritdoc cref="TokenizeScopeTokens" path="/param"/>
    public TokenizationResult<BinaryToken>? TokenizeBinaryTokens(
        LineText lineText, IStateStack? prevState = null, TimeSpan? timeLimit = null)
    {
        lock (_tokenizeLock)
        {
            return TokenizeCore<BinaryToken>(lineText, (StateStack?)prevState, true, timeLimit ?? TimeSpan.MaxValue);
        }
    }

    private TokenizationResult<TToken>? TokenizeCore<TToken>(
        LineText lineText,
        StateStack? prevState,
        bool emitBinaryTokens, TimeSpan timeLimit)
        where TToken : struct, IToken
    {
        var rootId = _rootId ??= CompileRootRule();

        bool isFirstLine;

        if (prevState == null || prevState.Equals(StateStack.EMPTY))
        {
            isFirstLine = true;
            BasicScopeAttributes rawDefaultMetadata = _basicScopeAttributesProvider.DefaultAttributes;

            var defaultTheme = rawDefaultMetadata.ThemeData[0];

            int defaultMetadata = EncodedTokenAttributes.Define(0, rawDefaultMetadata.LanguageId,
                rawDefaultMetadata.TokenType, null, defaultTheme.fontStyle, defaultTheme.foreground,
                defaultTheme.background);

            // The root rule has no Name when the grammarBase file has no scopeName
            var rootScopeName = GetRule(rootId)?.GetName(ReadOnlyMemory<char>.Empty, null);

            if (string.IsNullOrEmpty(rootScopeName))
                return null;

            BasicScopeAttributes rawRootMetadata = _basicScopeAttributesProvider.GetBasicScopeAttributes(rootScopeName.Value);
            int rootMetadata = AttributedScopeStack.MergeAttributes(defaultMetadata, null, rawRootMetadata);

            // One root Scope node per grammarBase and attributes: the Scope nodes pushed under it are reused across
            // documents (AttributedScopeStack caches its children).
            var scopeList = _rootScopes;

            if (scopeList == null || scopeList.TokenAttributes != rootMetadata || !scopeList.ScopePath.ContentEquals(rootScopeName.Value))
            {
                scopeList = new AttributedScopeStack(null, rootScopeName.Value, rootMetadata);
                _rootScopes = scopeList;
            }

            prevState = new StateStack(null, (RuleId)rootId!, -1, -1, false, null, scopeList, scopeList);
        }
        else
        {
            isFirstLine = false;
            prevState.Reset();
        }

        // The rules need a line break at the end. The copy is a string, not an array: the scanners
        // reuse each regex's last result only for immutable (string-backed) text.
        var data = lineText.Memory;
        bool hasLineBreak = data.Span.Contains('\n');
        var effectiveLineText = !hasLineBreak ? string.Concat(data, "\n").AsMemory() : data;
        int lineLength = effectiveLineText.Length;

        LineTokenBuilder<TToken> tokenBuilder
            = TokenBuilderFactory.CreateTokenBuilder<TToken>(lineLength, emitBinaryTokens, _tokenTypeMatchers, _context.BalancedBracketSelectors);

        var tokenizeResult = LineTokenizer.TokenizeLine(
            this,
            effectiveLineText, isFirstLine,
            0, prevState, tokenBuilder,
            true, timeLimit);

        /*
         *  LineTokens lineTokens = new LineTokens(emitBinaryTokens, _tokenTypeMatchers, _balancedBracketSelectors);
            TokenizeStringResult tokenizeResult = LineTokenizer.TokenizeString(this, effectiveLineText, isFirstLine, 0,  prevState, lineTokens, true, timeLimit);         
         */

        var tokens = tokenBuilder.GetTokens(tokenizeResult.Stack, lineLength);

        return new TokenizationResult<TToken>(null, tokenizeResult.Stack, tokens, prevState, tokenizeResult.StoppedEarly);
    }

    // The definition as created, before the engine adds its $self and $base rules to a copy of it
    internal IRawGrammar Definition => _definition.Value;

    // The regex patterns this grammarBase's scanners have parsed, shared by its rules.
    internal OnigPatternCache PatternCache { get; } = new();

    internal BasicScopeAttributes GetMetadataForScope(ReadOnlyMemory<char> scope)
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

                // add injections from the current grammarBase
                var rawInjections = grammar.Injections;

                if (rawInjections != null)
                {
                    foreach (var expression in rawInjections.Keys)
                    {
                        var rule = rawInjections[expression];
                        CollectInjections(field, expression.AsMemory(), rule, this, grammar);
                    }
                }

                // add injection grammars contributed for the current Scope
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
                                selector.AsMemory(),
                                (IRawRule)injectionGrammar,
                                this,
                                injectionGrammar);
                        }
                    }
                }

                // sort by Priority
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

    public bool IsCompiling
    {
        get
        {
            _isCompiling.Read(out bool value);
            return value;
        }
    }

    Rule IRuleRegistry.RegisterRule(Func<RuleId, Rule> factory)
    {
        // var id = new RuleId(++_lastRuleId);  -> original line of code!
        var id = (RuleId)(++_lastRuleId);
        var result = factory(id);
        _ruleId2desc[id] = result;
        return result;
    }

    Rule? IRuleRegistry.GetRule(RuleId patternId) => GetRule(patternId);

    IRawGrammar? IGrammarRegistry.GetExternalGrammar(ReadOnlyMemory<char> scopeName, IRawRepository repository) =>
        GetExternalGrammar(scopeName, repository);

    internal Rule? GetRule(RuleId? patternId)
    {
        if (patternId is null)
            return null;

        _ruleId2desc.TryGetValue((RuleId)patternId, out var result);
        return result;
    }

    private IRawGrammar? GetExternalGrammar(ReadOnlyMemory<char> scopeName, IRawRepository? repository = null)
    {
        if (_includedGrammars.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(scopeName.Span, out var value))
        {
            return value;
        }

        var rawIncludedGrammar = ResolveExternalGrammar(scopeName);

        if (rawIncludedGrammar != null)
        {
            var includedGrammar = InitGrammar(rawIncludedGrammar, repository?.Base);
            _includedGrammars[scopeName.ToString()] = includedGrammar;

            return includedGrammar;
        }

        return null;
    }

    internal void OnThemeChanged()
    {
        _basicScopeAttributesProvider.OnThemeChanged();
    }
}
