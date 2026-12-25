using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TextMateSharp.Internal.Utils;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Grammars;

internal sealed class BasicScopeAttributesProvider
{
    private static readonly BasicScopeAttributes _NULL_SCOPE_METADATA = new(0, 0, null!);

    private static readonly Regex STANDARD_TOKEN_TYPE_REGEXP = new(@"\b(comment|string|regex|meta\.embedded)\b");

    private readonly int _initialLanguage;
    private readonly IThemeProvider _themeProvider;
    private readonly Dictionary<string, BasicScopeAttributes> _cache = [];
    private BasicScopeAttributes _defaultAttributes;
    private readonly Dictionary<string, int> _embeddedLanguages;
    private readonly Regex? _embeddedLanguagesRegex;

    internal BasicScopeAttributesProvider(int initialLanguage, IThemeProvider themeProvider,
        Dictionary<string, int>? embeddedLanguages)
    {
        _initialLanguage = initialLanguage;
        _themeProvider = themeProvider;
        _defaultAttributes = new BasicScopeAttributes(
            _initialLanguage,
            OptionalStandardTokenType.NotSet,
            [_themeProvider.GetDefaults()]);

        // embeddedLanguages handling
        _embeddedLanguages = [];
        if (embeddedLanguages != null)
        {
            // If embeddedLanguages are configured, fill in `this.embeddedLanguages`
            foreach (string scope in embeddedLanguages.Keys)
            {
                int languageId = embeddedLanguages[scope];
                _embeddedLanguages[scope] = languageId;
            }
        }

        // create the regex
        var escapedScopes = _embeddedLanguages.Keys.Select(RegexSource.EscapeRegExpCharacters).ToList();

        if (escapedScopes.Count == 0)
        {
            // no scopes registered
            _embeddedLanguagesRegex = null;
        }
        else
        {
            List<string> reversedScopes = new List<string>(escapedScopes);
            reversedScopes.Sort(StringComparer.Ordinal);
            reversedScopes.Reverse();
            _embeddedLanguagesRegex = new Regex(
                "^((" +
                string.Join(")|(", reversedScopes) +
                "))($|\\.)");
        }
    }

    public void OnDidChangeTheme()
    {
        _cache.Clear();
        _defaultAttributes = new BasicScopeAttributes(
            _initialLanguage,
            OptionalStandardTokenType.NotSet,
            new List<ThemeTrieElementRule> { _themeProvider.GetDefaults() });
    }

    internal BasicScopeAttributes GetDefaultAttributes()
    {
        return _defaultAttributes;
    }

    internal BasicScopeAttributes GetBasicScopeAttributes(string? scopeName)
    {
        if (scopeName is null)
        {
            return _NULL_SCOPE_METADATA;
        }

        _cache.TryGetValue(scopeName, out var value);
        if (value != null)
        {
            return value;
        }

        value = DoGetMetadataForScope(scopeName);
        _cache[scopeName] = value;
        return value;
    }

    private BasicScopeAttributes DoGetMetadataForScope(string scopeName)
    {
        int languageId = ScopeToLanguage(scopeName);
        int standardTokenType = ToStandardTokenType(scopeName);
        List<ThemeTrieElementRule> themeData = _themeProvider.ThemeMatch(new[] { scopeName });

        return new BasicScopeAttributes(languageId, standardTokenType, themeData);
    }

    private int ScopeToLanguage(string scope)
    {
        if (scope is null)
        {
            return 0;
        }

        if (_embeddedLanguagesRegex is null)
        {
            // no scopes registered
            return 0;
        }

        var m = _embeddedLanguagesRegex.Match(scope);
        if (!m.Success)
        {
            // no scopes matched
            return 0;
        }

        string scopeName = m.Groups[1].Value;
        return _embeddedLanguages.TryGetValue(scopeName, out int value) ? value : 0;
    }

    private static int ToStandardTokenType(string tokenType)
    {
        Match m = STANDARD_TOKEN_TYPE_REGEXP.Match(tokenType);

        if (!m.Success)
            return OptionalStandardTokenType.NotSet;

        string group = m.Value;

        switch (group)
        {
            case "comment": return OptionalStandardTokenType.Comment;
            case "string": return OptionalStandardTokenType.String;
            case "regex": return OptionalStandardTokenType.RegEx;
            case "meta.embedded": return OptionalStandardTokenType.Other;
            default: throw new TMException("Unexpected match for standard token type!");
        }
    }
}