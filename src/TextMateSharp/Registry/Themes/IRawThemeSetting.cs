using System;

namespace TextMateSharp.Themes;

public interface IRawThemeSetting
{
    ReadOnlyMemory<char>? Name { get; }

    object? Scope { get; }

    IThemeSetting? Setting { get; }
}