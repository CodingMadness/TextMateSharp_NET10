using System;
using System.Collections.Generic;
using TextMateSharp.Extensions;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Themes;

public class ThemeTrieElement(
    ThemeTrieElementRule mainRule,
    List<ThemeTrieElementRule> rulesWithParentScopes,
    Dictionary<string /* segment */, ThemeTrieElement> children)
{

    // _themeTrieElementBrand: void;

    private readonly ThemeTrieElementRule mainRule = mainRule;
    private readonly List<ThemeTrieElementRule> rulesWithParentScopes = rulesWithParentScopes;
    private readonly Dictionary<string /* segment */, ThemeTrieElement> children = children;

    public ThemeTrieElement(ThemeTrieElementRule mainRule) :
        this(mainRule, [], [])
    {
    }

    public ThemeTrieElement(ThemeTrieElementRule mainRule, List<ThemeTrieElementRule> rulesWithParentScopes) :
        this(mainRule, rulesWithParentScopes, [])
    {

    }

    private static List<ThemeTrieElementRule> SortBySpecificity(List<ThemeTrieElementRule> arr)
    {
        if (arr.Count == 1)
        {
            return arr;
        }
        arr.Sort((a, b) => CmpBySpecificity(a, b));
        return arr;
    }

    private static int CmpBySpecificity(ThemeTrieElementRule a, ThemeTrieElementRule b)
    {
        if (a.scopeDepth == b.scopeDepth)
        {
            var aParentScopes = a.parentScopes;
            var bParentScopes = b.parentScopes;
            var aParentScopesLen = aParentScopes == null ? 0 : aParentScopes.Count;
            var bParentScopesLen = bParentScopes == null ? 0 : bParentScopes.Count;
            if (aParentScopes != null && bParentScopes != null && aParentScopesLen == bParentScopesLen)
            {
                for (var i = 0; i < aParentScopesLen; i++)
                {
                    var aLen = aParentScopes[i].Length;
                    var bLen = bParentScopes[i].Length;
                    if (aLen != bLen)
                    {
                        return bLen - aLen;
                    }
                }
            }
            return bParentScopesLen - aParentScopesLen;
        }
        return b.scopeDepth - a.scopeDepth;
    }

    public List<ThemeTrieElementRule> Match(ReadOnlyMemory<char> scope)
    {
        List<ThemeTrieElementRule> arr;
        if (scope.IsEmpty)
        {
            arr = new List<ThemeTrieElementRule>(rulesWithParentScopes.Count + 1);
            // A node created only on the way to a more specific Scope (`keyword` for a
            // `keyword.control` rule) has a main rule that sets nothing. Returned first, it
            // would hide the included theme's rule for the same Scope.
            if (!IsEmpty(mainRule))
                arr.Add(mainRule);
            arr.AddRange(rulesWithParentScopes);
            return SortBySpecificity(arr);
        }

        var dotIndex = scope.Span.IndexOf('.');
        ReadOnlyMemory<char> head;
        ReadOnlyMemory<char> tail;
        if (dotIndex == -1)
        {
            head = scope;
            tail = default;
        }
        else
        {
            head = scope[..dotIndex];
            tail = scope[(dotIndex + 1)..];
        }

        if (children.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(head.Span, out var value))
        {
            return value.Match(tail);
        }

        arr = new List<ThemeTrieElementRule>(rulesWithParentScopes.Count + 1);
        if (mainRule.foreground > 0)
            arr.Add(mainRule);
        arr.AddRange(rulesWithParentScopes);
        return SortBySpecificity(arr);
    }

    private static bool IsEmpty(ThemeTrieElementRule rule)
    {
        return rule is { foreground: 0, background: 0, fontStyle: FontStyle.NotSet };
    }

    public void Insert(ReadOnlyMemory<char>? name, int scopeDepth, ReadOnlyMemory<char> scope, StringList? parentScopes, FontStyle fontStyle, int foreground,
        int background)
    {
        if (scope.IsEmpty)
        {
            DoInsertHere(name, scopeDepth, parentScopes, fontStyle, foreground, background);
            return;
        }

        var dotIndex = scope.Span.IndexOf('.');
        ReadOnlyMemory<char> head;
        ReadOnlyMemory<char> tail;
        if (dotIndex == -1)
        {
            head = scope;
            tail = default;
        }
        else
        {
            head = scope[..dotIndex];
            tail = scope[(dotIndex + 1)..];
        }

        ThemeTrieElement child;
        if (children.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(head.Span, out var value))
        {
            child = value;
        }
        else
        {
            child = new ThemeTrieElement(mainRule.Clone(),
                ThemeTrieElementRule.CloneArr(rulesWithParentScopes));
            children[head.ToString()] = child;
        }

        child.Insert(name, scopeDepth + 1, tail, parentScopes, fontStyle, foreground, background);
    }

    private void DoInsertHere(ReadOnlyMemory<char>? name, int scopeDepth, StringList? parentScopes, FontStyle fontStyle, int foreground,
        int background)
    {

        if (parentScopes == null)
        {
            // Merge into the main rule
            mainRule.AcceptOverwrite(name, scopeDepth, fontStyle, foreground, background);
            return;
        }

        // Try to merge into existing rule
        foreach (var rule in rulesWithParentScopes)
        {
            if (StringUtils.StrArrCmp(rule.parentScopes, parentScopes) == 0)
            {
                // bingo! => we get to merge this into an existing one
                rule.AcceptOverwrite(rule.name, scopeDepth, fontStyle, foreground, background);
                return;
            }
        }

        // Must add a new rule

        // Inherit from main rule
        if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(mainRule.name))
        {
            name = mainRule.name;
        }
        if (fontStyle == FontStyle.NotSet)
        {
            fontStyle = mainRule.fontStyle;
        }
        if (foreground == 0)
        {
            foreground = mainRule.foreground;
        }
        if (background == 0)
        {
            background = mainRule.background;
        }

        rulesWithParentScopes.Add(
            new ThemeTrieElementRule(name, scopeDepth, parentScopes, fontStyle, foreground, background));
    }

    public override int GetHashCode()
    {
        return children.GetHashCode() +
               mainRule.GetHashCode() +
               rulesWithParentScopes.GetHashCode();
    }

    public override bool Equals(object? obj)
    {
        if (this == obj)
        {
            return true;
        }
        if (obj == null)
        {
            return false;
        }
        if (GetType() != obj.GetType())
        {
            return false;
        }
        var other = (ThemeTrieElement)obj;
        return Equals(children, other.children) && Equals(mainRule, other.mainRule) && Equals(rulesWithParentScopes, other.rulesWithParentScopes);
    }
}