using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars.Resources;
using CharacterPair = System.Collections.Generic.IList<char>;
using StringPair = System.Collections.Generic.IList<System.ReadOnlyMemory<char>>;

namespace TextMateSharp.Grammars;

public class LanguageConfiguration
{
    public ReadOnlyMemory<char>? AutoCloseBefore { get; set; }

    public Folding? Folding { get; set; }

    public StringPair[]? Brackets { get; set; }

    public Comments? Comments { get; set; }

    public AutoClosingPairs? AutoClosingPairs { get; set; }

    public CharacterPair[]? SurroundingPairs { get; set; }

    public Indentation? IndentationRules { get; set; }

    public EnterRules? EnterRules { get; set; }

    public static LanguageConfiguration? Load(string grammarName, ReadOnlyMemory<char>? configurationFile)
    {
        if (string.IsNullOrEmpty(configurationFile))
            return null;

        using (var stream = ResourceLoader.TryOpenLanguageConfiguration(grammarName, configurationFile.Value.ToString()))
        {
            if (stream == null)
                return null;

            using (var reader = new StreamReader(stream))
            {
                return Parse(reader.ReadToEnd().AsMemory());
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
            return Parse(reader.ReadToEnd().AsMemory());
        }
    }

    public static LanguageConfiguration? Parse(ReadOnlyMemory<char> jsonContent)
    {
        var json = JsonElementExtensions.ParseJson(jsonContent);
        if (!json.HasValue)
            return null;

        var config = new LanguageConfiguration
        {
            AutoCloseBefore = json.Get("autoCloseBefore").Text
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
            OffSide = node.Get("offSide").Flag
        };

        var markers = node.Get("markers");
        if (markers.HasValue)
        {
            folding.Markers = new Markers
            {
                Start = markers.Get("start").Text,
                End = markers.Get("end").Text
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
                brackets.Add([bracketPair[0].Text ?? default, bracketPair[1].Text ?? default]);
            }
        }
        return brackets.ToArray();
    }

    private static Comments ParseComments(JsonElement node)
    {
        var comments = new Comments
        {
            LineComment = node.Get("lineComment").Text
        };

        var blockComment = node.Get("blockComment");
        if (blockComment.IsArray && blockComment.GetArrayLength() >= 2)
        {
            comments.BlockComment =
            [
                blockComment[0].Text ?? default,
                blockComment[1].Text ?? default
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
                    var value = charNode.Text;
                    if (!string.IsNullOrEmpty(value))
                    {
                        pair.Add(value.Value.Span[0]);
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
                    Open = pairNode.Get("open").Text ?? default,
                    Close = pairNode.Get("close").Text ?? default
                };

                var notInNodes = pairNode.Get("notIn");
                if (notInNodes.IsArray)
                {
                    var notIn = new List<ReadOnlyMemory<char>>();
                    foreach (var notInNode in notInNodes.EnumerateArray())
                    {
                        notIn.Add(notInNode.Text ?? default);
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
                    var value = charNode.Text;
                    if (!string.IsNullOrEmpty(value))
                    {
                        pair.Add(value.Value.Span[0]);
                    }
                }
                if (pair.Count > 0)
                {
                    surroundingPairs.Add(pair.ToArray());
                }
            }
            else if (pairNode.IsObject)
            {
                ReadOnlyMemory<char>? open = pairNode.Get("open").Text;
                ReadOnlyMemory<char>? close = pairNode.Get("close").Text;
                if (!string.IsNullOrEmpty(open) && !string.IsNullOrEmpty(close))
                {
                    surroundingPairs.Add(new char[] { open.Value.Span[0], close.Value.Span[0] });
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

    private static ReadOnlyMemory<char> GetPatternValue(JsonElement node)
    {
        // The pattern itself, or an object that holds it
        var pattern = node.IsObject ? node.Get("pattern") : node;
        return pattern.ValueKind == JsonValueKind.String ? pattern.GetString().AsMemory() : default;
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
            rule.ActionIndent = action.Get("indent").Text;
            rule.AppendText = action.Get("appendText").Text;
        }

        return rule;
    }
}


public class Region
{
    public ReadOnlyMemory<char>? Prefix { get; set; }

    public ReadOnlyMemory<char>[] Body { get; set; } = [];

    public ReadOnlyMemory<char>? Description { get; set; }
}

public class Markers
{
    public ReadOnlyMemory<char>? Start { get; set; }

    public ReadOnlyMemory<char>? End { get; set; }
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
    public ReadOnlyMemory<char>? LineComment { get; set; }

    public StringPair? BlockComment { get; set; }
}

public class Indentation
{
    public ReadOnlyMemory<char> Increase { get; set; }

    public ReadOnlyMemory<char> Decrease { get; set; }

    public ReadOnlyMemory<char> Unindent { get; set; }

    public bool IsEmpty
    {
        get
        {
            return Increase.IsEmpty || Decrease.IsEmpty;
        }
    }
}

public class EnterRule
{
    public ReadOnlyMemory<char> BeforeText { get; set; }

    public ReadOnlyMemory<char> AfterText { get; set; }

    public ReadOnlyMemory<char>? ActionIndent { get; set; }

    public ReadOnlyMemory<char>? AppendText { get; set; }
}

public class EnterRules
{
    public IList<EnterRule> Rules { get; } = [];
}

public class AutoPair
{
    public ReadOnlyMemory<char> Open { get; set; }

    public ReadOnlyMemory<char> Close { get; set; }

    public StringPair? NotIn { get; set; }
}

public class AutoClosingPairs
{
    public CharacterPair[] CharPairs { get; set; } = new CharacterPair[] { };

    public AutoPair[] AutoPairs { get; set; } = new AutoPair[] { };
}

public class LanguageSnippet
{
    public ReadOnlyMemory<char>? Prefix { get; set; }

    public ReadOnlyMemory<char>[] Body { get; set; } = [];

    public ReadOnlyMemory<char>? Description { get; set; }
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
            using (var stream = ResourceLoader.TryOpenLanguageSnippet(grammarName, snippet.Path.ToString()))
            {
                if (stream == null)
                    continue;

                using (var reader = new StreamReader(stream))
                {
                    return Parse(reader.ReadToEnd().AsMemory());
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
            return Parse(reader.ReadToEnd().AsMemory());
        }
    }

    public static LanguageSnippets? Parse(ReadOnlyMemory<char> jsonContent)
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
                Prefix = property.Value.Get("prefix").Text,
                Description = property.Value.Get("description").Text
            };

            var body = property.Value.Get("body");
            if (body.IsArray)
            {
                var bodyList = new List<ReadOnlyMemory<char>>();
                foreach (var bodyNode in body.EnumerateArray())
                {
                    bodyList.Add(bodyNode.Text ?? default);
                }
                snippet.Body = bodyList.ToArray();
            }
            else if (body.ValueKind == JsonValueKind.String)
            {
                snippet.Body = [body.GetString().AsMemory()];
            }

            // The last of two snippets with the same Name wins
            snippets.Snippets[property.Name] = snippet;
        }

        return snippets;
    }
}