using System;
using System.Collections.Generic;
using TextMateSharp.Extensions;

namespace TextMateSharp.Themes;

public class ThemeTrieElementRule(
    ReadOnlyMemory<char>? name,
    int scopeDepth,
    StringList? parentScopes,
    FontStyle fontStyle,
    int foreground,
    int background)
{
    public int scopeDepth = scopeDepth;
    public StringList? parentScopes = parentScopes;
    public FontStyle fontStyle = fontStyle;
    public int foreground = foreground;
    public int background = background;
    public ReadOnlyMemory<char>? name = name;

    public ThemeTrieElementRule Clone()
    {
        return new ThemeTrieElementRule(name, scopeDepth, parentScopes, fontStyle, foreground, background);
    }

    public static List<ThemeTrieElementRule> CloneArr(List<ThemeTrieElementRule> arr)
    {
        var r = new List<ThemeTrieElementRule>(arr.Count);
        for (int i = 0, len = arr.Count; i < len; i++)
        {
            r.Add(arr[i].Clone());
        }
        return r;
    }

    public void AcceptOverwrite(ReadOnlyMemory<char>? name, int scopeDepth, FontStyle fontStyle, int foreground, int background)
    {
        if (this.scopeDepth > scopeDepth)
        {
            // console.log('how did this happen?');
        }
        else
        {
            this.scopeDepth = scopeDepth;
        }
        // console.log('TODO -> my depth: ' + this.scopeDepth + ', overwriting depth: ' + scopeDepth);
        if (fontStyle != FontStyle.NotSet)
        {
            this.fontStyle = fontStyle;
        }
        if (foreground != 0)
        {
            this.foreground = foreground;
        }
        if (background != 0)
        {
            this.background = background;
        }
        if (!string.IsNullOrEmpty(name))
        {
            this.name = name;
        }
    }

    public override int GetHashCode()
    {
        return background.GetHashCode() +
               fontStyle.GetHashCode() +
               foreground.GetHashCode() +
               (parentScopes?.GetHashCode() ?? 0) +
               scopeDepth.GetHashCode();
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
        var other = (ThemeTrieElementRule)obj;
        
        return background == other.background && fontStyle == other.fontStyle && foreground == other.foreground &&
               Equals(parentScopes, other.parentScopes) && scopeDepth == other.scopeDepth;
    }
}
