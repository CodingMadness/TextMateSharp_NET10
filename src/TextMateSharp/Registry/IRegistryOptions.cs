using System;
using TextMateSharp.Internal.Themes;
using TextMateSharp.Internal.Types;
using TextMateSharp.Registry.Themes;

namespace TextMateSharp.Registry;

public interface IRegistryOptions
{
    IRawTheme? GetTheme(ReadOnlyMemory<char> scopeName);
    IRawGrammar? GetGrammar(ReadOnlyMemory<char> scopeName);
    StringList? GetInjections(ReadOnlyMemory<char> scopeName);
    IRawTheme GetDefaultTheme();
}

public class DefaultLocator : IRegistryOptions
{
    public StringList? GetInjections(ReadOnlyMemory<char> scopeName)
    {
        return null;
    }

    public IRawTheme GetDefaultTheme()
    {
        // A registry always has a theme: this one has no rules
        return new ThemeRaw();
    }

    public IRawTheme? GetTheme(ReadOnlyMemory<char> scopeName)
    {
        return null;
    }

    public IRawGrammar? GetGrammar(ReadOnlyMemory<char> scopeName)
    {
        return null;
    }
}