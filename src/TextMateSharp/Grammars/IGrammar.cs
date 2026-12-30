using System;
using System.Text;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Grammars;

public interface IGrammar
{
    bool IsCompiling { get; }
    string? Name { get; }
    string ScopeName { get; }
    Lazy<StringBuilder>? FileTypes { get; }

    internal TokenizeLineResult Tokenize(LineText lineText, StateStack? prevState, bool emitBinaryTokens, TimeSpan timeLimit)
    {
        // The grammar is compiled lazily on first use, and its rules cache and mutate their
        // compiled patterns while tokenizing, so tokenizing is serialized per grammar instance.
        // This lets the same grammar be shared by several threads (e.g. several editors).
        lock (_tokenizeLock)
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

            // Check if we need to append newline

            ReadOnlyMemory<char> effectiveLineText;
            if (lineText.Length == 0 || lineText.Data[^1] != '\n')
            {
                // Only add \n if the passed lineText didn't have it. The copy is a string, not an array: the scanners
                // reuse each regex's last result only for immutable (string-backed) text.
                effectiveLineText = string.Concat(lineText.Data, "\n".AsSpan()).AsMemory();
            }
            else
            {
                effectiveLineText = lineText;
            }

            int lineLength = effectiveLineText.Length;
            LineTokenBuilder lineTokenBuilder = new(emitBinaryTokens, _tokenTypeMatchers, balancedBracketSelectors);

            var tokenizeResult = LineTokenizer.TokenizeString(this, effectiveLineText, isFirstLine,
                0, prevState, lineTokenBuilder,
                true, timeLimit);

            var result = lineTokenBuilder.GetResult(tokenizeResult.Stack, lineLength);
            return new TokenizeLineResult(result, tokenizeResult.Stack, tokenizeResult.StoppedEarly);
        }
    }
    
    public ITokenizeLineResult TokenizeLine(LineText lineText, IStateStack? prevState, bool emitBinaryTokens, TimeSpan timeLimit)
    {
        return Tokenize(lineText.Memory, (StateStack?)prevState, emitBinaryTokens, timeLimit);
    }
    
    public ITokenizeLineResult TokenizeScopeTokens(LineText lineText)
    {
        return TokenizeLine(lineText, null!, false,TimeSpan.MaxValue);
    }

    public ITokenizeLineResult TokenizeBinaryTokens(LineText lineText)
    {
        return TokenizeLine(lineText, null!, true,TimeSpan.MaxValue);
    }
}