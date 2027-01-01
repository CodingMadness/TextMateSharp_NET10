using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TextMateSharp.Registry.Themes;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Themes;

public class ThemeRaw : Dictionary<string, object?>, IRawTheme, IRawThemeSetting, IThemeSetting
{
    private static readonly string NAME = "name";
    private static readonly string INCLUDE = "include";
    private static readonly string SETTINGS = "settings";
    private static readonly string COLORS = "colors";
    private static readonly string TOKEN_COLORS = "tokenColors";
    private static readonly string SCOPE = "scope";
    private static readonly string FONT_STYLE = "fontStyle";
    private static readonly string BACKGROUND = "background";
    private static readonly string FOREGROUND = "foreground";

    public ReadOnlyMemory<char>? Name => TryGetObject<string>(NAME)?.AsMemory();

    public ReadOnlyMemory<char>? Include => TryGetObject<string>(INCLUDE)?.AsMemory();

    public ICollection<IRawThemeSetting>? Settings
    {
        get
        {
            var result = TryGetObject<ICollection>(SETTINGS);

            return result?.OfType<IRawThemeSetting>().ToList();
        }
    }

    public ICollection<IRawThemeSetting>? TokenColors
    {
        get
        {
            var result = TryGetObject<ICollection>(TOKEN_COLORS);

            return result?.OfType<IRawThemeSetting>().ToList();
        }
    }

    public ICollection<KeyValuePair<string,object?>>? GuiColors
    {
        get
        {
            var result = TryGetObject<ICollection>(COLORS);

            return result?.OfType<KeyValuePair<string,object?>>().ToList();
        }
    }

    public object? Scope => TryGetObject<object>(SCOPE);

    public IThemeSetting? Setting => TryGetObject<IThemeSetting>(SETTINGS);

    public object? FontStyle => TryGetObject<object>(FONT_STYLE);

    public ReadOnlyMemory<char>? Background => TryGetObject<string>(BACKGROUND)?.AsMemory();

    public ReadOnlyMemory<char>? Foreground => TryGetObject<string>(FOREGROUND)?.AsMemory();

    private T? TryGetObject<T>(string key)
    {
        if (!TryGetValue(key, out var result))
            return default;

        // A value of another type, such as a number where a theme should have a string,
        // is left out as if the key weren't there
        return result is T value ? value : default;
    }
}