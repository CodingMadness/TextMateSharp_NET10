using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Internal.Matcher;

public interface IMatchesName<T>
{
    bool Match(IList<string> names, T scopes);
}

public sealed class NameMatcher : IMatchesName<IList<string>>
{
    public static readonly IMatchesName<IList<string>> Default = new NameMatcher();

    public bool Match(IList<string> identifers, IList<string> scopes)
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

    private static bool ScopesAreMatching(string thisScopeName, string scopeName)
    {
        if (thisScopeName == null)
        {
            return false;
        }
        if (thisScopeName.Equals(scopeName))
        {
            return true;
        }
        var len = scopeName.Length;
        return thisScopeName.Length > len && thisScopeName[len] == '.' && thisScopeName.SubstringAtIndexes(0, len).Equals(scopeName);
    }
}
