using System;

namespace TextMateSharp.Themes;

public interface IThemeSetting
{
    object? FontStyle { get; }

    ReadOnlyMemory<char>? Background { get; }

    ReadOnlyMemory<char>? Foreground { get; }
}