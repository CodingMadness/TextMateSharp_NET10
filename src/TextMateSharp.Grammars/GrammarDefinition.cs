using System.Collections.Generic;
using System.IO;
using System.Text.Json;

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

// A grammar as a package.json lists it, not to be confused with the GrammarBase that tokenizes
public class GrammarContribution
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
    public List<GrammarContribution>? Grammars { get; set; }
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
        var json = JsonElementExtensions.ParseJson(jsonContent);
        if (!json.HasValue)
            return null;

        var definition = new GrammarDefinition
        {
            Name = json.Get("Name").Text,
            DisplayName = json.Get("displayName").Text,
            Description = json.Get("description").Text,
            Version = json.Get("version").Text,
            Publisher = json.Get("publisher").Text,
            License = json.Get("license").Text
        };

        var engines = json.Get("engines");
        if (engines.HasValue)
        {
            definition.Engines = new Engines
            {
                VsCode = engines.Get("vscode").Text
            };
        }

        var scripts = json.Get("scripts");
        if (scripts.HasValue)
        {
            definition.Scripts = new Scripts
            {
                UpdateGrammar = scripts.Get("update-grammar").Text
            };
        }

        var repository = json.Get("repository");
        if (repository.HasValue)
        {
            definition.Repository = new Repository
            {
                Type = repository.Get("type").Text,
                Url = repository.Get("url").Text
            };
        }

        var contributes = json.Get("contributes");
        if (contributes.HasValue)
        {
            definition.Contributes = ParseContributes(contributes);
        }

        return definition;
    }

    private static Contributes ParseContributes(JsonElement node)
    {
        var contributes = new Contributes();

        var languages = node.Get("languages");
        if (languages.IsArray)
        {
            contributes.Languages = [];
            foreach (var langNode in languages.EnumerateArray())
            {
                var language = new Language
                {
                    Id = langNode.Get("id").Text ?? string.Empty,
                    ConfigurationFile = GetNullableString(langNode.Get("configuration"))
                };

                var extensions = langNode.Get("extensions");
                if (extensions.IsArray)
                {
                    language.Extensions = [];
                    foreach (var ext in extensions.EnumerateArray())
                    {
                        language.Extensions.Add(ext.Text ?? string.Empty);
                    }
                }

                var aliases = langNode.Get("aliases");
                if (aliases.IsArray)
                {
                    language.Aliases = [];
                    foreach (var alias in aliases.EnumerateArray())
                    {
                        language.Aliases.Add(alias.Text ?? string.Empty);
                    }
                }

                var mimeTypes = langNode.Get("mimetypes");
                if (mimeTypes.IsArray)
                {
                    language.MimeTypes = [];
                    foreach (var mime in mimeTypes.EnumerateArray())
                    {
                        language.MimeTypes.Add(mime.Text ?? string.Empty);
                    }
                }

                contributes.Languages.Add(language);
            }
        }

        var grammars = node.Get("grammars");
        if (grammars.IsArray)
        {
            contributes.Grammars = [];
            foreach (var grammarNode in grammars.EnumerateArray())
            {
                var grammar = new GrammarContribution
                {
                    Language = grammarNode.Get("language").Text,
                    ScopeName = grammarNode.Get("scopeName").Text ?? string.Empty,
                    Path = grammarNode.Get("path").Text ?? string.Empty
                };

                var injectTo = grammarNode.Get("injectTo");
                if (injectTo.IsArray)
                {
                    grammar.InjectTo = [];
                    foreach (var scope in injectTo.EnumerateArray())
                    {
                        grammar.InjectTo.Add(scope.Text ?? string.Empty);
                    }
                }

                contributes.Grammars.Add(grammar);
            }
        }

        var snippets = node.Get("snippets");
        if (snippets.IsArray)
        {
            contributes.Snippets = [];
            foreach (var snippetNode in snippets.EnumerateArray())
            {
                contributes.Snippets.Add(new Snippet
                {
                    Language = snippetNode.Get("language").Text,
                    Path = snippetNode.Get("path").Text ?? string.Empty
                });
            }
        }

        return contributes;
    }

    /// <summary>
    /// The text, or null when it is missing or empty.
    /// </summary>
    private static string? GetNullableString(JsonElement node)
    {
        var value = node.Text;
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
