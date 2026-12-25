using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TextMateSharp.Themes;

namespace TextMateSharp.Internal.Themes;

public class ThemeRaw : Dictionary<string, object>, IRawTheme, IRawThemeSetting, IThemeSetting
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

    public string GetName()
    {
        return TryGetObject<string>(NAME);
    }

    public string GetInclude()
    {
        return TryGetObject<string>(INCLUDE);
    }

    public ICollection<IRawThemeSetting> GetSettings()
    {
        ICollection result = TryGetObject<ICollection>(SETTINGS);

        if (result == null)
            return null;

        return result.OfType<IRawThemeSetting>().ToList();
    }

    public ICollection<IRawThemeSetting> GetTokenColors()
    {
        ICollection result = TryGetObject<ICollection>(TOKEN_COLORS);

        if (result == null)
            return null;

        return result.OfType<IRawThemeSetting>().ToList();
    }

    public ICollection<KeyValuePair<string,object>> GetGuiColors()
    {
        ICollection result = TryGetObject<ICollection>(COLORS);

        if (result == null)
            return null;

        return result.OfType<KeyValuePair<string,object>>().ToList();
    }

    public object GetScope()
    {
        return TryGetObject<object>(SCOPE);
    }

    public IThemeSetting GetSetting()
    {
        return TryGetObject<IThemeSetting>(SETTINGS);
    }

    public object GetFontStyle()
    {
        return TryGetObject<object>(FONT_STYLE);
    }

    public string GetBackground()
    {
        return TryGetObject<string>(BACKGROUND);
    }

    public string GetForeground()
    {
        return TryGetObject<string>(FOREGROUND);
    }

    private T TryGetObject<T>(string key)
    {
        if (!TryGetValue(key, out var result))
            return default(T);

        // A value of another type, such as a number where a theme should have a string,
        // is left out as if the key weren't there
        return result is T value ? value : default(T);
    }
}