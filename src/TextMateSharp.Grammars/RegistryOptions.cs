using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TextMateSharp.Grammars.Resources;
using TextMateSharp.Internal.Parser.reader;
using TextMateSharp.Internal.Themes.reader;
using TextMateSharp.Internal.Types;
using TextMateSharp.Registry;
using TextMateSharp.Themes;

namespace TextMateSharp.Grammars;

public class RegistryOptions : IRegistryOptions
{
    private readonly ThemeName _defaultTheme;

    private readonly Dictionary<string, GrammarDefinition> _availableGrammars = [];

    public RegistryOptions(ThemeName defaultTheme)
    {
        _defaultTheme = defaultTheme;
        InitializeAvailableGrammars();
    }

    /// <summary>
    /// load from local folder like structure in project
    /// </summary>
    /// <param Name="dirPath"></param>
    /// <param Name="overwrite"></param>
    public void LoadFromLocalDir(string dirPath, bool overwrite = false)
    {
        var directories = new DirectoryInfo(dirPath).GetDirectories();
        foreach (var directory in directories)
        {
            var grammar = directory.Name.ToUpper();
            var packageFileInfo = directory.GetFiles("package.json").FirstOrDefault();
            if (packageFileInfo == null)
                continue;
            LoadFromLocalFile(grammar, packageFileInfo, overwrite);
        }
    }


    /// <summary>
    /// load from local file
    /// </summary>
    /// <param Name="grammarName"></param>
    /// <param Name="packageJsonFileInfo"></param>
    /// <param Name="overwrite"></param>
    public void LoadFromLocalFile(string grammarName, string packageJsonFileInfo, bool overwrite = false)
    {
        LoadFromLocalFile(grammarName, new FileInfo(packageJsonFileInfo), overwrite);
    }

    /// <summary>
    /// load from local file
    /// </summary>
    /// <param Name="grammarName"></param>
    /// <param Name="packageJsonFileInfo"></param>
    /// <param Name="overwrite"></param>
    public void LoadFromLocalFile(string grammarName, FileInfo packageJsonFileInfo, bool overwrite = false)
    {
        if (_availableGrammars.ContainsKey(grammarName) && !overwrite)
        {
            return;
        }

        if (!packageJsonFileInfo.Exists)
            return;
        var baseDir = packageJsonFileInfo.Directory?.FullName ?? string.Empty;
        using (Stream stream = packageJsonFileInfo.OpenRead())
        {
            var definition = GrammarDefinition.Parse(stream);
            if (definition == null)
            {
                return;
            }

            var contributes = definition.Contributes;
            if (contributes?.Languages != null)
            {
                foreach (var language in contributes.Languages)
                {
                    if (string.IsNullOrEmpty(language.ConfigurationFile))
                    {
                        language.Configuration = null;
                        continue;
                    }

                    var path = Path.GetFullPath(Path.Combine(baseDir, language.ConfigurationFile));
                    language.Configuration = LanguageConfiguration.LoadFromLocal(path);
                }
            }

            if (contributes?.Snippets != null)
            {
                definition.LanguageSnippets = new LanguageSnippets();
                foreach (var snippet in contributes.Snippets)
                {
                    var path = Path.GetFullPath(Path.Combine(baseDir, snippet.Path));
                    var configuration = LanguageSnippets.LoadFromLocal(path);
                    if (configuration == null) continue;
                    definition.LanguageSnippets = configuration;
                    break;
                }
            }

            if (contributes?.Grammars != null)
            {
                foreach (var grammar in contributes.Grammars)
                {
                    if (string.IsNullOrEmpty(grammar.Path.Trim()))
                        continue;
                    var path = Path.GetFullPath(Path.Combine(baseDir, grammar.Path));
                    grammar.Path = path;
                }
            }


            _availableGrammars.Add(grammarName, definition);
        }
    }

    public List<Language> AvailableLanguages
    {
        get
        {
            var result = new List<Language>();

            foreach (var definition in _availableGrammars.Values)
            {
                foreach (var language in definition.Contributes?.Languages ?? [])
                {
                    if (language.Aliases == null || language.Aliases.Count == 0)
                        continue;

                    if (!HasGrammar(language.Id, definition.Contributes?.Grammars ?? []))
                        continue;

                    result.Add(language);
                }
            }

            return result;
        }
    }

    public IEnumerable<GrammarDefinition> AvailableGrammarDefinitions => new List<GrammarDefinition>(_availableGrammars.Values);

    public Language? GetLanguageByExtension(string extension)
    {
        foreach (var definition in _availableGrammars.Values)
        {
            foreach (var language in definition.Contributes?.Languages ?? [])
            {
                if (language.Extensions == null)
                    continue;

                foreach (var languageExtension in language.Extensions)
                {
                    if (extension.Equals(languageExtension,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return language;
                    }
                }
            }
        }

        return null;
    }

    public string? GetScopeByExtension(string extension)
    {
        foreach (var definition in _availableGrammars.Values)
        {
            foreach (var language in definition.Contributes?.Languages ?? [])
            {
                if (language.Extensions == null)
                    continue;

                foreach (var languageExtension in language.Extensions)
                {
                    if (extension.Equals(languageExtension,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var grammar in definition.Contributes?.Grammars ?? [])
                        {
                            if (language.Id == grammar.Language)
                                return grammar.ScopeName;
                        }

                        foreach (var grammar in definition.Contributes?.Grammars ?? [])
                        {
                            return grammar.ScopeName;
                        }
                    }
                }
            }
        }

        return null;
    }

    public string? GetScopeByLanguageId(string languageId)
    {
        if (string.IsNullOrEmpty(languageId))
            return null;

        foreach (var definition in _availableGrammars.Values)
        {
            foreach (var grammar in definition.Contributes?.Grammars ?? [])
            {
                if (languageId.Equals(grammar.Language))
                    return grammar.ScopeName;
            }
        }

        return null;
    }

    public IRawTheme LoadTheme(ThemeName name)
    {
        var themeFile = GetThemeFile(name);
        return GetTheme(themeFile)
            ?? throw new FileNotFoundException("The theme '" + themeFile + "' was not found.");
    }

    /// <summary>
    /// Returns the Scope names of the grammars to inject into <paramref Name="scopeName"/>:
    /// those whose package.json lists the Scope, or a prefix of it, in injectTo, as VS Code
    /// does (source.js also injects into source.js.jsx). Returns null when there are none.
    /// </summary>
    public ICollection<string>? GetInjections(string scopeName)
    {
        if (string.IsNullOrEmpty(scopeName))
            return null;

        List<string>? result = null;
        var scopeParts = scopeName.Split('.');

        for (var i = 1; i <= scopeParts.Length; i++)
        {
            var subScopeName = string.Join(".", scopeParts, 0, i);

            foreach (var definition in _availableGrammars.Values)
            {
                if (definition.Contributes?.Grammars == null)
                    continue;

                foreach (var grammar in definition.Contributes.Grammars)
                {
                    if (grammar.InjectTo == null || string.IsNullOrEmpty(grammar.ScopeName))
                        continue;

                    if (!grammar.InjectTo.Contains(subScopeName))
                        continue;

                    if (result == null)
                        result = [];

                    if (!result.Contains(grammar.ScopeName))
                        result.Add(grammar.ScopeName);
                }
            }
        }

        return result;
    }

    public IRawTheme? GetTheme(string scopeName)
    {
        var themeStream = ResourceLoader.TryOpenThemeStream(scopeName.Replace("./", string.Empty));

        if (themeStream == null)
            return null;

        using (themeStream)
        using (var reader = new StreamReader(themeStream))
        {
            return ThemeReader.ReadThemeSync(reader);
        }
    }

    public IRawGrammar? GetGrammar(string scopeName)
    {
        Stream? grammarStream = null;
        var grammarFile = GetGrammarFile(scopeName);
        if (grammarFile == null)
        {
            return null;
        }

        if (grammarFile.IsAbsoluteUri)
        {
            if (grammarFile.IsFile)
            {
                grammarStream = File.OpenRead(grammarFile.LocalPath);
            }
        }
        else
        {
            grammarStream = ResourceLoader.TryOpenGrammarStream(grammarFile.OriginalString);
        }

        if (grammarStream == null)
            return null;

        using (grammarStream)
        {
            return GrammarReader.ReadGrammarSync(grammarStream);
        }
    }

    public IRawTheme GetDefaultTheme()
    {
        return LoadTheme(_defaultTheme);
    }

    private void InitializeAvailableGrammars()
    {
        foreach (var grammar in GrammarNames.SupportedGrammars)
        {
            using (var stream = ResourceLoader.OpenGrammarPackage(grammar))
            {
                var definition = GrammarDefinition.Parse(stream)
                    ?? throw new InvalidDataException("The grammar package '" + grammar + "' is empty.");

                foreach (var language in definition.Contributes?.Languages ?? [])
                {
                    language.Configuration = LanguageConfiguration.Load(
                        grammar,
                        language.ConfigurationFile);
                }

                definition.LanguageSnippets = LanguageSnippets.Load(
                    grammar,
                    definition.Contributes);

                _availableGrammars.Add(grammar, definition);
            }
        }
    }

    private Uri? GetGrammarFile(string scopeName)
    {
        foreach (var grammarName in _availableGrammars.Keys)
        {
            var definition = _availableGrammars[grammarName];

            foreach (var grammar in definition.Contributes?.Grammars ?? [])
            {
                if (scopeName.Equals(grammar.ScopeName))
                {
                    var grammarPath = grammar.Path;
                    if (Path.IsPathRooted(grammarPath))
                    {
                        return new Uri(grammarPath);
                    }

                    if (grammarPath.StartsWith("./"))
                        grammarPath = grammarPath.Substring(2);
                    grammarPath = grammarPath.Replace("/", ".");
                    return new Uri(grammarName.ToLower() + "." + grammarPath, UriKind.Relative);
                }
            }
        }

        return null;
    }

    private string GetThemeFile(ThemeName name)
    {
        switch (name)
        {
            case ThemeName.Abbys:
                return "abyss-color-theme.json";
            case ThemeName.Dark:
                return "dark_vs.json";
            case ThemeName.DarkPlus:
                return "dark_plus.json";
            case ThemeName.DimmedMonokai:
                return "dimmed-monokai-color-theme.json";
            case ThemeName.KimbieDark:
                return "kimbie-dark-color-theme.json";
            case ThemeName.Light:
                return "light_vs.json";
            case ThemeName.LightPlus:
                return "light_plus.json";
            case ThemeName.Monokai:
                return "monokai-color-theme.json";
            case ThemeName.OneDark:
                return "onedark-color-theme.json";
            case ThemeName.QuietLight:
                return "quietlight-color-theme.json";
            case ThemeName.Red:
                return "Red-color-theme.json";
            case ThemeName.SolarizedDark:
                return "solarized-dark-color-theme.json";
            case ThemeName.SolarizedLight:
                return "solarized-light-color-theme.json";
            case ThemeName.TomorrowNightBlue:
                return "tomorrow-night-blue-color-theme.json";
            case ThemeName.HighContrastLight:
                return "hc_light.json";
            case ThemeName.HighContrastDark:
                return "hc_black.json";
            case ThemeName.Dracula:
                return "dracula-color-theme.json";
            case ThemeName.AtomOneLight:
                return "atom-one-light-color-theme.json";
            case ThemeName.AtomOneDark:
                return "atom-one-dark-color-theme.json";
            case ThemeName.VisualStudioLight:
                return "visual-studio-light-theme.json";
            case ThemeName.VisualStudioDark:
                return "visual-studio-dark-theme.json";
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, null);
        }
    }

    private static bool HasGrammar(string id, List<GrammarContribution> grammars)
    {
        foreach (var grammar in grammars)
        {
            if (id == grammar.Language)
                return true;
        }

        return false;
    }
}