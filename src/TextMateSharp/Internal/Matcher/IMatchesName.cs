using System;

namespace TextMateSharp.Internal.Matcher;

public interface IMatchesName<in T>
{
    bool Match(StringList names, T scopes);
}

public sealed class NameMatcher : IMatchesName<StringList>
{
    public static readonly IMatchesName<StringList> Default = new NameMatcher();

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

    private static bool ScopesAreMatching(ReadOnlyMemory<char> thisScopeName, ReadOnlyMemory<char> scopeName)
    {
        var thisSpan = thisScopeName.Span;
        var len = scopeName.Length;
        return thisSpan.StartsWith(scopeName.Span) && (thisSpan.Length == len || thisSpan[len] == '.');
    }
}
