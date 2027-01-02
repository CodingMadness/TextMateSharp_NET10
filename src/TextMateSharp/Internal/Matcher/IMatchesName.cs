using System;

namespace TextMateSharp.Internal.Matcher;

public sealed class NameMatcher
{
    public static readonly NameMatcher Default = new();

    private static bool ScopesAreMatching(ReadOnlyMemory<char> thisScopeName, ReadOnlyMemory<char> scopeName)
    {
        var thisSpan = thisScopeName.Span;
        var len = scopeName.Length;
        return thisSpan.StartsWith(scopeName.Span) && (thisSpan.Length == len || thisSpan[len] == '.');
    }

    public bool Match(StringList identifers, StringList scopes)
    {
        ArgumentNullException.ThrowIfNull(identifers);
        ArgumentNullException.ThrowIfNull(scopes);

        if (scopes.Count < identifers.Count)
        {
            return false;
        }

        var lastIndex = 0;

        foreach (var identifier in identifers)
        {
            var found = false;

            for (var i = lastIndex; i < scopes.Count; i++)
            {
                if (ScopesAreMatching(scopes[i], identifier))
                {
                    // Start the next search immediately after the current match
                    lastIndex = i + 1;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }
}
