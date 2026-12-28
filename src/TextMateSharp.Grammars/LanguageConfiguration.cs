using System.Collections.Generic;
using System.IO;
using TextMateSharp.Grammars.Resources;
using TextMateSharp.Internal.Parser.Json;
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
        var json = JSON.Parse(jsonContent);
        if (json == null)
            return null;

        var config = new LanguageConfiguration
        {
            AutoCloseBefore = json["autoCloseBefore"]
        };

        // Parse folding
        var folding = json["folding"];
        if (folding != null && !folding.IsNull)
        {
            config.Folding = ParseFolding(folding);
        }

        // Parse brackets
        var brackets = json["brackets"];
        if (brackets != null && brackets.IsArray)
        {
            config.Brackets = ParseBrackets(brackets);
        }

        // Parse comments
        var comments = json["comments"];
        if (comments != null && !comments.IsNull)
        {
            config.Comments = ParseComments(comments);
        }

        // Parse autoClosingPairs
        var autoClosingPairs = json["autoClosingPairs"];
        if (autoClosingPairs != null && autoClosingPairs.IsArray)
        {
            config.AutoClosingPairs = ParseAutoClosingPairs(autoClosingPairs);
        }

        // Parse surroundingPairs
        var surroundingPairs = json["surroundingPairs"];
        if (surroundingPairs != null && surroundingPairs.IsArray)
        {
            config.SurroundingPairs = ParseSurroundingPairs(surroundingPairs);
        }

        // Parse indentationRules
        var indentationRules = json["indentationRules"];
        if (indentationRules != null && !indentationRules.IsNull)
        {
            config.IndentationRules = ParseIndentation(indentationRules);
        }

        // Parse onEnterRules
        var onEnterRules = json["onEnterRules"];
        if (onEnterRules != null && onEnterRules.IsArray)
        {
            config.EnterRules = ParseEnterRules(onEnterRules);
        }

        return config;
    }

    private static Folding ParseFolding(JSONNode node)
    {
        var folding = new Folding
        {
            OffSide = node["offSide"]
        };

        var markers = node["markers"];
        if (markers != null && !markers.IsNull)
        {
            folding.Markers = new Markers
            {
                Start = markers["start"],
                End = markers["end"]
            };
        }

        return folding;
    }

    private static StringPair[] ParseBrackets(JSONNode node)
    {
        var brackets = new List<StringPair>();
        foreach (var bracketPair in node.Children)
        {
            if (bracketPair.IsArray && bracketPair.Count >= 2)
            {
                brackets.Add([bracketPair[0]!.Value, bracketPair[1]!.Value]);
            }
        }
        return brackets.ToArray();
    }

    private static Comments ParseComments(JSONNode node)
    {
        var comments = new Comments
        {
            LineComment = node["lineComment"]
        };

        var blockComment = node["blockComment"];
        if (blockComment != null && blockComment.IsArray && blockComment.Count >= 2)
        {
            comments.BlockComment =
            [
                blockComment[0]!.Value,
                blockComment[1]!.Value
            ];
        }

        return comments;
    }

    private static AutoClosingPairs ParseAutoClosingPairs(JSONNode node)
    {
        var autoClosingPairs = new AutoClosingPairs();
        var charPairs = new List<CharacterPair>();
        var autoPairs = new List<AutoPair>();

        foreach (var pairNode in node.Children)
        {
            if (pairNode.IsArray)
            {
                // It's a simple character pair like ["(", ")"]
                var pair = new List<char>();
                foreach (var charNode in pairNode.Children)
                {
                    var value = charNode.Value;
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
                    Open = (string?)pairNode["open"] ?? string.Empty,
                    Close = (string?)pairNode["close"] ?? string.Empty
                };

                var notInNodes = pairNode["notIn"];
                if (notInNodes != null && notInNodes.IsArray)
                {
                    var notIn = new List<string>();
                    foreach (var notInNode in notInNodes.Children)
                    {
                        notIn.Add(notInNode.Value);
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

    private static CharacterPair[] ParseSurroundingPairs(JSONNode node)
    {
        var surroundingPairs = new List<CharacterPair>();

        foreach (var pairNode in node.Children)
        {
            if (pairNode.IsArray)
            {
                var pair = new List<char>();
                foreach (var charNode in pairNode.Children)
                {
                    var value = charNode.Value;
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
                string? open = pairNode["open"];
                string? close = pairNode["close"];
                if (!string.IsNullOrEmpty(open) && !string.IsNullOrEmpty(close))
                {
                    surroundingPairs.Add(new char[] { open[0], close[0] });
                }
            }
        }

        return surroundingPairs.ToArray();
    }

    private static Indentation ParseIndentation(JSONNode node)
    {
        var indentation = new Indentation();

        // Handle both string format and object format with pattern property
        indentation.Increase = GetPatternValue(node["increaseIndentPattern"]);
        indentation.Decrease = GetPatternValue(node["decreaseIndentPattern"]);
        indentation.Unindent = GetPatternValue(node["unIndentedLinePattern"]);

        return indentation;
    }

    private static string GetPatternValue(JSONNode? node)
    {
        if (node == null || node.IsNull)
            return string.Empty;

        if (node.IsString)
            return node.Value;

        var pattern = node["pattern"];
        if (node.IsObject && pattern != null)
            return pattern.Value;

        return string.Empty;
    }

    private static EnterRules ParseEnterRules(JSONNode node)
    {
        var enterRules = new EnterRules();

        foreach (var ruleNode in node.Children)
        {
            if (ruleNode.IsObject)
            {
                enterRules.Rules.Add(ParseEnterRule(ruleNode));
            }
        }

        return enterRules;
    }

    private static EnterRule ParseEnterRule(JSONNode node)
    {
        var rule = new EnterRule();

        // beforeText can be a string or an object with pattern
        rule.BeforeText = GetPatternValue(node["beforeText"]);
        rule.AfterText = GetPatternValue(node["afterText"]);

        // action is an object with indent/appendText
        var action = node["action"];
        if (action != null && !action.IsNull)
        {
            rule.ActionIndent = action["indent"];
            rule.AppendText = action["appendText"];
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
    public IList<EnterRule> Rules { get; set; } = [];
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
    public IDictionary<string, LanguageSnippet> Snippets { get; set; } = new Dictionary<string, LanguageSnippet>();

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
        var json = JSON.Parse(jsonContent);
        if (json == null)
            return null;

        var snippets = new LanguageSnippets();

        foreach (var kvp in json.Linq)
        {
            var snippet = new LanguageSnippet
            {
                Prefix = kvp.Value["prefix"],
                Description = kvp.Value["description"]
            };

            var body = kvp.Value["body"];
            if (body != null)
            {
                if (body.IsArray)
                {
                    var bodyList = new List<string>();
                    foreach (var bodyNode in body.Children)
                    {
                        bodyList.Add(bodyNode.Value);
                    }
                    snippet.Body = bodyList.ToArray();
                }
                else if (body.IsString)
                {
                    snippet.Body = new string[] { body.Value };
                }
            }

            snippets.Snippets.Add(kvp.Key, snippet);
        }

        return snippets;
    }
}