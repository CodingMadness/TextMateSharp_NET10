using System.Collections.Generic;
using System.IO;
using TextMateSharp.Internal.Parser.Json;

namespace TextMateSharp.Grammars;
public class Engines
{
    public string? VsCode { get; set; }
}

public class Scripts
{
    public string? UpdateGrammar { get; set; }
}

public class Language
{
    public string Id { get; set; } = string.Empty;
    public List<string>? Extensions { get; set; }
    public List<string>? Aliases { get; set; }
    public string? ConfigurationFile { get; set; }
    public LanguageConfiguration? Configuration {get; set;}
    public List<string>? MimeTypes { get; set; }

    public override string ToString()
    {
        if (Aliases != null && Aliases.Count > 0)
            return string.Format("{0} ({1})", Aliases[0], Id);

        return Id;
    }
}

public class Grammar
{
    // Null for a grammar that serves no language, such as one that is only injected or included
    public string? Language { get; set; }
    public string ScopeName { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public List<string>? InjectTo { get; set; }
}

public class Snippet
{
    public string? Language { get; set; }
    public string Path { get; set; } = string.Empty;
}

public class Contributes
{
    public List<Language>? Languages { get; set; }
    public List<Grammar>? Grammars { get; set; }
    public List<Snippet>? Snippets { get; set; }
}

public class Repository
{
    public string? Type { get; set; }
    public string? Url { get; set; }
}

public class GrammarDefinition
{
    public string? Name { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Version { get; set; }
    public string? Publisher { get; set; }
    public string? License { get; set; }
    public Engines? Engines { get; set; }
    public Scripts? Scripts { get; set; }
    public Contributes? Contributes { get; set; }
    public Repository? Repository { get; set; }
    public LanguageSnippets? LanguageSnippets { get; set; }

    public static GrammarDefinition? Parse(Stream stream)
    {
        using (var reader = new StreamReader(stream))
        {
            return Parse(reader.ReadToEnd());
        }
    }

    public static GrammarDefinition? Parse(string jsonContent)
    {
        var json = JSON.Parse(jsonContent);
        if (json == null)
            return null;

        var definition = new GrammarDefinition
        {
            Name = json["name"],
            DisplayName = json["displayName"],
            Description = json["description"],
            Version = json["version"],
            Publisher = json["publisher"],
            License = json["license"]
        };

        var engines = json["engines"];
        if (engines != null && !engines.IsNull)
        {
            definition.Engines = new Engines
            {
                VsCode = engines["vscode"]
            };
        }

        var scripts = json["scripts"];
        if (scripts != null && !scripts.IsNull)
        {
            definition.Scripts = new Scripts
            {
                UpdateGrammar = scripts["update-grammar"]
            };
        }

        var repository = json["repository"];
        if (repository != null && !repository.IsNull)
        {
            definition.Repository = new Repository
            {
                Type = repository["type"],
                Url = repository["url"]
            };
        }

        var contributes = json["contributes"];
        if (contributes != null && !contributes.IsNull)
        {
            definition.Contributes = ParseContributes(contributes);
        }

        return definition;
    }

    private static Contributes ParseContributes(JSONNode node)
    {
        var contributes = new Contributes();

        var languages = node["languages"];
        if (languages != null && languages.IsArray)
        {
            contributes.Languages = [];
            foreach (var langNode in languages.Children)
            {
                var language = new Language
                {
                    Id = (string?)langNode["id"] ?? string.Empty,
                    ConfigurationFile = GetNullableString(langNode["configuration"])
                };

                var extensions = langNode["extensions"];
                if (extensions != null && extensions.IsArray)
                {
                    language.Extensions = [];
                    foreach (var ext in extensions.Children)
                    {
                        language.Extensions.Add(ext.Value);
                    }
                }

                var aliases = langNode["aliases"];
                if (aliases != null && aliases.IsArray)
                {
                    language.Aliases = [];
                    foreach (var alias in aliases.Children)
                    {
                        language.Aliases.Add(alias.Value);
                    }
                }

                var mimeTypes = langNode["mimetypes"];
                if (mimeTypes != null && mimeTypes.IsArray)
                {
                    language.MimeTypes = [];
                    foreach (var mime in mimeTypes.Children)
                    {
                        language.MimeTypes.Add(mime.Value);
                    }
                }

                contributes.Languages.Add(language);
            }
        }

        var grammars = node["grammars"];
        if (grammars != null && grammars.IsArray)
        {
            contributes.Grammars = [];
            foreach (var grammarNode in grammars.Children)
            {
                var grammar = new Grammar
                {
                    Language = grammarNode["language"],
                    ScopeName = (string?)grammarNode["scopeName"] ?? string.Empty,
                    Path = (string?)grammarNode["path"] ?? string.Empty
                };

                var injectTo = grammarNode["injectTo"];
                if (injectTo != null && injectTo.IsArray)
                {
                    grammar.InjectTo = [];
                    foreach (var scope in injectTo.Children)
                    {
                        grammar.InjectTo.Add(scope.Value);
                    }
                }

                contributes.Grammars.Add(grammar);
            }
        }

        var snippets = node["snippets"];
        if (snippets != null && snippets.IsArray)
        {
            contributes.Snippets = [];
            foreach (var snippetNode in snippets.Children)
            {
                contributes.Snippets.Add(new Snippet
                {
                    Language = snippetNode["language"],
                    Path = (string?)snippetNode["path"] ?? string.Empty
                });
            }
        }

        return contributes;
    }

    /// <summary>
    /// Helper to convert SimpleJSON string values to null when empty.
    /// SimpleJSON returns "" for missing keys, but we need null for proper semantics.
    /// </summary>
    private static string? GetNullableString(JSONNode? node)
    {
        if (node == null || node.IsNull)
            return null;
            
        var value = node.Value;
        return string.IsNullOrEmpty(value) ? null : value;
    }
}