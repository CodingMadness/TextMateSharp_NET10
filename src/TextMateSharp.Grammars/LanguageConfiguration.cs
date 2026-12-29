using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using TextMateSharp.Grammars.Resources;
using CharacterPair = System.Collections.Generic.IList<char>;
using StringPair = System.Collections.Generic.IList<string>;

namespace TextMateSharp.Grammars;

public class LanguageConfiguration
{
    public string? AutoCloseBefore { get; set; }

    public Folding? Folding { get; set; }

    public StringPair[]? Brackets { get; set; }

    public Comments? Comments { get; set; }

    public AutoClosingPairs? AutoClosingPairs { get; set; }

    public CharacterPair[]? SurroundingPairs { get; set; }

    public Indentation? IndentationRules { get; set; }

    public EnterRules? EnterRules { get; set; }

    public static LanguageConfiguration? Load(string grammarName, string? configurationFile)
    {
        if (string.IsNullOrEmpty(configurationFile))
            return null;

        using (var stream = ResourceLoader.TryOpenLanguageConfiguration(grammarName, configurationFile))
        {
            if (stream == null)
                return null;

            using (var reader = new StreamReader(stream))
            {
                return Parse(reader.ReadToEnd());
            }
        }
    }

    public static LanguageConfiguration? LoadFromLocal(string configurationFile)
    {
        var fileInfo = new FileInfo(configurationFile);
        if (!fileInfo.Exists)
        {
            return null;
        }
        using (var fileStream = fileInfo.OpenRead())
        using (var reader = new StreamReader(fileStream))
        {
            return Parse(reader.ReadToEnd());
        }
    }

    public static LanguageConfiguration? Parse(string jsonContent)
    {
        var json = JsonElementExtensions.ParseJson(jsonContent);
        if (!json.HasValue)
            return null;

        var config = new LanguageConfiguration
        {
            AutoCloseBefore = json.Get("autoCloseBefore").GetText()
        };

        // Parse folding
        var folding = json.Get("folding");
        if (folding.HasValue)
        {
            config.Folding = ParseFolding(folding);
        }

        // Parse brackets
        var brackets = json.Get("brackets");
        if (brackets.IsArray)
        {
            config.Brackets = ParseBrackets(brackets);
        }

        // Parse comments
        var comments = json.Get("comments");
        if (comments.HasValue)
        {
            config.Comments = ParseComments(comments);
        }

        // Parse autoClosingPairs
        var autoClosingPairs = json.Get("autoClosingPairs");
        if (autoClosingPairs.IsArray)
        {
            config.AutoClosingPairs = ParseAutoClosingPairs(autoClosingPairs);
        }

        // Parse surroundingPairs
        var surroundingPairs = json.Get("surroundingPairs");
        if (surroundingPairs.IsArray)
        {
            config.SurroundingPairs = ParseSurroundingPairs(surroundingPairs);
        }

        // Parse indentationRules
        var indentationRules = json.Get("indentationRules");
        if (indentationRules.HasValue)
        {
            config.IndentationRules = ParseIndentation(indentationRules);
        }

        // Parse onEnterRules
        var onEnterRules = json.Get("onEnterRules");
        if (onEnterRules.IsArray)
        {
            config.EnterRules = ParseEnterRules(onEnterRules);
        }

        return config;
    }

    private static Folding ParseFolding(JsonElement node)
    {
        var folding = new Folding
        {
            OffSide = node.Get("offSide").GetFlag()
        };

        var markers = node.Get("markers");
        if (markers.HasValue)
        {
            folding.Markers = new Markers
            {
                Start = markers.Get("start").GetText(),
                End = markers.Get("end").GetText()
            };
        }

        return folding;
    }

    private static StringPair[] ParseBrackets(JsonElement node)
    {
        var brackets = new List<StringPair>();
        foreach (var bracketPair in node.EnumerateArray())
        {
            if (bracketPair.IsArray && bracketPair.GetArrayLength() >= 2)
            {
                brackets.Add([bracketPair[0].GetText() ?? string.Empty, bracketPair[1].GetText() ?? string.Empty]);
            }
        }
        return brackets.ToArray();
    }

    private static Comments ParseComments(JsonElement node)
    {
        var comments = new Comments
        {
            LineComment = node.Get("lineComment").GetText()
        };

        var blockComment = node.Get("blockComment");
        if (blockComment.IsArray && blockComment.GetArrayLength() >= 2)
        {
            comments.BlockComment =
            [
                blockComment[0].GetText() ?? string.Empty,
                blockComment[1].GetText() ?? string.Empty
            ];
        }

        return comments;
    }

    private static AutoClosingPairs ParseAutoClosingPairs(JsonElement node)
    {
        var autoClosingPairs = new AutoClosingPairs();
        var charPairs = new List<CharacterPair>();
        var autoPairs = new List<AutoPair>();

        foreach (var pairNode in node.EnumerateArray())
        {
            if (pairNode.IsArray)
            {
                // It's a simple character pair like ["(", ")"]
                var pair = new List<char>();
                foreach (var charNode in pairNode.EnumerateArray())
                {
                    var value = charNode.GetText();
                    if (!string.IsNullOrEmpty(value))
                    {
                        pair.Add(value[0]);
                    }
                }
                if (pair.Count > 0)
                {
                    charPairs.Add(pair);
                }
            }
            else if (pairNode.IsObject)
            {
                // It's an object like {"open": "(", "close": ")", "notIn": ["string"]}
                var autoPair = new AutoPair
                {
                    Open = pairNode.Get("open").GetText() ?? string.Empty,
                    Close = pairNode.Get("close").GetText() ?? string.Empty
                };

                var notInNodes = pairNode.Get("notIn");
                if (notInNodes.IsArray)
                {
                    var notIn = new List<string>();
                    foreach (var notInNode in notInNodes.EnumerateArray())
                    {
                        notIn.Add(notInNode.GetText() ?? string.Empty);
                    }
                    autoPair.NotIn = notIn;
                }

                autoPairs.Add(autoPair);
            }
        }

        autoClosingPairs.CharPairs = charPairs.ToArray();
        autoClosingPairs.AutoPairs = autoPairs.ToArray();

        return autoClosingPairs;
    }

    private static CharacterPair[] ParseSurroundingPairs(JsonElement node)
    {
        var surroundingPairs = new List<CharacterPair>();

        foreach (var pairNode in node.EnumerateArray())
        {
            if (pairNode.IsArray)
            {
                var pair = new List<char>();
                foreach (var charNode in pairNode.EnumerateArray())
                {
                    var value = charNode.GetText();
                    if (!string.IsNullOrEmpty(value))
                    {
                        pair.Add(value[0]);
                    }
                }
                if (pair.Count > 0)
                {
                    surroundingPairs.Add(pair.ToArray());
                }
            }
            else if (pairNode.IsObject)
            {
                string? open = pairNode.Get("open").GetText();
                string? close = pairNode.Get("close").GetText();
                if (!string.IsNullOrEmpty(open) && !string.IsNullOrEmpty(close))
                {
                    surroundingPairs.Add(new char[] { open[0], close[0] });
                }
            }
        }

        return surroundingPairs.ToArray();
    }

    private static Indentation ParseIndentation(JsonElement node)
    {
        var indentation = new Indentation();

        // Handle both string format and object format with pattern property
        indentation.Increase = GetPatternValue(node.Get("increaseIndentPattern"));
        indentation.Decrease = GetPatternValue(node.Get("decreaseIndentPattern"));
        indentation.Unindent = GetPatternValue(node.Get("unIndentedLinePattern"));

        return indentation;
    }

    private static string GetPatternValue(JsonElement node)
    {
        // The pattern itself, or an object that holds it
        var pattern = node.IsObject ? node.Get("pattern") : node;
        return pattern.ValueKind == JsonValueKind.String ? pattern.GetString()! : string.Empty;
    }

    private static EnterRules ParseEnterRules(JsonElement node)
    {
        var enterRules = new EnterRules();

        foreach (var ruleNode in node.EnumerateArray())
        {
            if (ruleNode.IsObject)
            {
                enterRules.Rules.Add(ParseEnterRule(ruleNode));
            }
        }

        return enterRules;
    }

    private static EnterRule ParseEnterRule(JsonElement node)
    {
        var rule = new EnterRule();

        // beforeText can be a string or an object with pattern
        rule.BeforeText = GetPatternValue(node.Get("beforeText"));
        rule.AfterText = GetPatternValue(node.Get("afterText"));

        // action is an object with indent/appendText
        var action = node.Get("action");
        if (action.HasValue)
        {
            rule.ActionIndent = action.Get("indent").GetText();
            rule.AppendText = action.Get("appendText").GetText();
        }

        return rule;
    }
}


public class Region
{
    public string? Prefix { get; set; }

    public string[] Body { get; set; } = [];

    public string? Description { get; set; }
}

public class Markers
{
    public string? Start { get; set; }

    public string? End { get; set; }
}

public class Folding
{
    public bool OffSide { get; set; }

    public Markers? Markers { get; set; }

    public bool IsEmpty
    {
        get
        {
            return Markers == null || string.IsNullOrEmpty(Markers.Start) || string.IsNullOrEmpty(Markers.End);
        }
    }
}

public class Comments
{
    public string? LineComment { get; set; }

    public StringPair? BlockComment { get; set; }
}

public class Indentation
{
    public string Increase { get; set; } = string.Empty;

    public string Decrease { get; set; } = string.Empty;

    public string Unindent { get; set; } = string.Empty;

    public bool IsEmpty
    {
        get
        {
            return string.IsNullOrEmpty(Increase) || string.IsNullOrEmpty(Decrease);
        }
    }
}

public class EnterRule
{
    public string BeforeText { get; set; } = string.Empty;

    public string AfterText { get; set; } = string.Empty;

    public string? ActionIndent { get; set; }

    public string? AppendText { get; set; }
}

public class EnterRules
{
    public IList<EnterRule> Rules { get; } = [];
}

public class AutoPair
{
    public string Open { get; set; } = string.Empty;

    public string Close { get; set; } = string.Empty;

    public StringPair? NotIn { get; set; }
}

public class AutoClosingPairs
{
    public CharacterPair[] CharPairs { get; set; } = new CharacterPair[] { };

    public AutoPair[] AutoPairs { get; set; } = new AutoPair[] { };
}

public class LanguageSnippet
{
    public string? Prefix { get; set; }

    public string[] Body { get; set; } = [];

    public string? Description { get; set; }
}

public class LanguageSnippets
{
    public IDictionary<string, LanguageSnippet> Snippets { get; } = new Dictionary<string, LanguageSnippet>();

    public static LanguageSnippets? Load(string grammarName, Contributes? contributes)
    {
        if (contributes == null || contributes.Snippets == null)
            return null;

        foreach (var snippet in contributes.Snippets)
        {
            using (var stream = ResourceLoader.TryOpenLanguageSnippet(grammarName, snippet.Path))
            {
                if (stream == null)
                    continue;

                using (var reader = new StreamReader(stream))
                {
                    return Parse(reader.ReadToEnd());
                }
            }
        }

        return new LanguageSnippets();
    }

    public static LanguageSnippets? LoadFromLocal(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
        {
            return null;
        }
        using (var fileStream = fileInfo.OpenRead())
        using (var reader = new StreamReader(fileStream))
        {
            return Parse(reader.ReadToEnd());
        }
    }

    public static LanguageSnippets? Parse(string jsonContent)
    {
        var json = JsonElementExtensions.ParseJson(jsonContent);
        if (!json.HasValue)
            return null;

        var snippets = new LanguageSnippets();

        if (!json.IsObject)
            return snippets;

        foreach (var property in json.EnumerateObject())
        {
            var snippet = new LanguageSnippet
            {
                Prefix = property.Value.Get("prefix").GetText(),
                Description = property.Value.Get("description").GetText()
            };

            var body = property.Value.Get("body");
            if (body.IsArray)
            {
                var bodyList = new List<string>();
                foreach (var bodyNode in body.EnumerateArray())
                {
                    bodyList.Add(bodyNode.GetText() ?? string.Empty);
                }
                snippet.Body = bodyList.ToArray();
            }
            else if (body.ValueKind == JsonValueKind.String)
            {
                snippet.Body = [body.GetString()!];
            }

            // The last of two snippets with the same name wins
            snippets.Snippets[property.Name] = snippet;
        }

        return snippets;
    }
}