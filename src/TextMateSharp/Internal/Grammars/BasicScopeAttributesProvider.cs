using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TextMateSharp.Internal.Utils;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

internal sealed partial class BasicScopeAttributesProvider
{
    private static readonly Regex STANDARD_TOKEN_TYPE_REGEXP = MyRegex();

    private readonly int _initialLanguage;
    private readonly IThemeProvider _themeProvider;
    private readonly Dictionary<ReadOnlyMemory<char>, BasicScopeAttributes> _cache = [];
    private readonly Dictionary<ReadOnlyMemory<char>, int> _embeddedLanguages;
    private readonly Regex? _embeddedLanguagesRegex;

    internal BasicScopeAttributesProvider(int initialLanguage, IThemeProvider themeProvider,
        Dictionary<ReadOnlyMemory<char>, int>? embeddedLanguages)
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
        var escapedScopes = _embeddedLanguages.Keys.Select(RegexSource.EscapeRegExpCharacters).ToList();

        if (escapedScopes.Count == 0)
        {
            // no Scopes registered
            _embeddedLanguagesRegex = null;
        }
        else
        {
            var reversedScopes = new List<ReadOnlyMemory<char>>(escapedScopes);
            reversedScopes.Sort((IComparer<ReadOnlyMemory<char>>?)StringComparer.Ordinal);
            reversedScopes.Reverse();
            _embeddedLanguagesRegex = new Regex(
                "^((" +
                string.Join(")|(", reversedScopes) +
                "))($|\\.)");
        }
    }

    public void OnThemeChanged()
    {
        _cache.Clear();
        DefaultAttributes = new BasicScopeAttributes(
            _initialLanguage,
            OptionalStandardTokenType.NotSet,
            [_themeProvider.Defaults]);
    }

    internal BasicScopeAttributes DefaultAttributes { get; private set; }

    internal BasicScopeAttributes GetBasicScopeAttributes(ReadOnlyMemory<char> scopeName)
    {
        //ArgumentException.ThrowIfNullOrWhiteSpace(scopeName);

        _cache.TryGetValue(scopeName, out var value);
        if (value != null)
        {
            return value;
        }

        value = DoGetMetadataForScope(scopeName);
        _cache[scopeName] = value;
        return value;
    }

    private BasicScopeAttributes DoGetMetadataForScope(ReadOnlyMemory<char> scopeName)
    {
        var languageId = ScopeToLanguage(scopeName);
        var standardTokenType = ToStandardTokenType(scopeName);
        var themeData = _themeProvider.ThemeMatch(new[] { scopeName });

        return new BasicScopeAttributes(languageId, standardTokenType, themeData);
    }

    private int ScopeToLanguage(ReadOnlyMemory<char> scope)
    {
        if (_embeddedLanguagesRegex is null)
        {
            // no Scopes registered
            return 0;
        }

        var m = _embeddedLanguagesRegex.Match(scope);
        if (!m.Success)
        {
            // no Scopes matched
            return 0;
        }

        var scopeName = m.Groups[1].Value.AsMemory();
        return _embeddedLanguages.TryGetValue(scopeName, out var value) ? value : 0;
    }

    private static int ToStandardTokenType(ReadOnlyMemory<char> tokenType)
    {
        var m = STANDARD_TOKEN_TYPE_REGEXP.Match(tokenType);

        if (!m.Success)
            return OptionalStandardTokenType.NotSet;

        var group = m.Value;

        switch (group)
        {
            case "comment": return OptionalStandardTokenType.Comment;
            case "string": return OptionalStandardTokenType.String;
            case "regex": return OptionalStandardTokenType.RegEx;
            case "meta.embedded": return OptionalStandardTokenType.Other;
            default: throw new TMException("Unexpected match for standard token type!");
        }
    }

    [GeneratedRegex(@"\b(comment|string|regex|meta\.embedded)\b")]
    private static partial Regex MyRegex();
}
