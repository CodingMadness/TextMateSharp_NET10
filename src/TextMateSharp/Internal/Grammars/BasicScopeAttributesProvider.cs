using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TextMateSharp.Internal.Utils;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

internal sealed partial class BasicScopeAttributesProvider
{
    private static readonly Regex STANDARD_TOKEN_TYPE_REGEXP = StandardTokenTypeRegex();

    private readonly int _initialLanguage;
    private readonly IThemeProvider _themeProvider;
    private readonly Dictionary<string, BasicScopeAttributes> _cache = [];
    private readonly Dictionary<string, int> _embeddedLanguages;
    private readonly Regex? _embeddedLanguagesRegex;

    internal BasicScopeAttributesProvider(int initialLanguage, IThemeProvider themeProvider, IDictionary<string, int>? embeddedLanguages)
    {
        _initialLanguage = initialLanguage;
        _themeProvider = themeProvider;
        DefaultAttributes = new BasicScopeAttributes(
            _initialLanguage,
            OptionalStandardTokenType.NotSet,
            [_themeProvider.Defaults]);

        // embeddedLanguages handling
        _embeddedLanguages = [];

        if (embeddedLanguages != null)
        {
            // If embeddedLanguages are configured, fill in `this.embeddedLanguages`
            foreach (var scope in embeddedLanguages.Keys)
            {
                var languageId = embeddedLanguages[scope];
                _embeddedLanguages[scope] = languageId;
            }
        }

        // create the regex
        var escapedScopes = _embeddedLanguages.Keys.Select(scope => RegexSource.EscapeRegExpCharacters(scope.AsMemory())).ToList();

        if (escapedScopes.Count == 0)
        {
            // no Scopes registered
            _embeddedLanguagesRegex = null;
        }
        else
        {
            var reversedScopes = new List<ReadOnlyMemory<char>>(escapedScopes);
            reversedScopes.Sort((a, b) => a.Span.SequenceCompareTo(b.Span));
            reversedScopes.Reverse();
            _embeddedLanguagesRegex = new Regex(
                "^((" +
                string.Join(")|(", reversedScopes) +
                "))(?=$|\\.)");
        }
    }

    public void OnThemeChanged()
    {
        _cache.Clear();
        DefaultAttributes = new BasicScopeAttributes(_initialLanguage, OptionalStandardTokenType.NotSet, [_themeProvider.Defaults]);
    }

    internal BasicScopeAttributes DefaultAttributes { get; private set; }

    internal BasicScopeAttributes GetBasicScopeAttributes(ReadOnlyMemory<char> scopeName)
    {
        //ArgumentException.ThrowIfNullOrWhiteSpace(scopeName);

        var alternativeDict = _cache.GetAlternateLookup<ReadOnlySpan<char>>();
        var scopeSpan = scopeName.Span;

        if (alternativeDict.TryGetValue(scopeSpan, out var value) && value != null)
        {
            return value;
        }

        value = DoGetMetadataForScope(scopeName);
        alternativeDict[scopeSpan] = value;
        return value;
    }

    private BasicScopeAttributes DoGetMetadataForScope(ReadOnlyMemory<char> scopeName)
    {
        var languageId = ScopeToLanguage(scopeName);
        var standardTokenType = ToStandardTokenType(scopeName);
        var themeData = _themeProvider.ThemeMatch([scopeName]);
        return new BasicScopeAttributes(languageId, standardTokenType, themeData);
    }

    private int ScopeToLanguage(ReadOnlyMemory<char> scope)
    {
        if (_embeddedLanguagesRegex is null)
        {
            // no Scopes registered
            return 0;
        }

        // The lookahead keeps the dot after the scope out of the match
        var matches = _embeddedLanguagesRegex.EnumerateMatches(scope.Span);

        if (!matches.MoveNext())
        {
            // no Scopes matched
            return 0;
        }

        var languages = _embeddedLanguages.GetAlternateLookup<ReadOnlySpan<char>>();
        return languages.TryGetValue(scope.Span.Slice(matches.Current.Index, matches.Current.Length), out var value) ? value : 0;
    }

    private static int ToStandardTokenType(ReadOnlyMemory<char> tokenType)
    {
        var matches = STANDARD_TOKEN_TYPE_REGEXP.EnumerateMatches(tokenType.Span);

        if (!matches.MoveNext())
            return OptionalStandardTokenType.NotSet;

        int index = matches.Current.Index;
        int length = matches.Current.Length;

        return tokenType.Span.Slice(index, length) switch
        {
            "comment" => OptionalStandardTokenType.Comment,
            "string" => OptionalStandardTokenType.String,
            "regex" => OptionalStandardTokenType.RegEx,
            "meta.embedded" => OptionalStandardTokenType.Other,
            _ => throw new TMException("Unexpected match for standard token type!"),
        };
    }

    [GeneratedRegex(@"\b(comment|string|regex|meta\.embedded)\b")]
    private static partial Regex StandardTokenTypeRegex();
}
