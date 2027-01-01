using System.IO;
using System.Text;
using TextMateSharp.Internal.Parser;
using TextMateSharp.Registry.Themes;

namespace TextMateSharp.Internal.Themes.reader;

public static class ThemeReader
{
    /// <exception cref="InvalidDataException">The contents hold no JSON object at their root.</exception>
    /// <exception cref="System.Text.Json.JsonException">The contents are not valid JSON.</exception>
    public static IRawTheme ReadThemeSync(StreamReader reader)
    {
        var contents = reader.ReadToEnd();
        var root = string.IsNullOrWhiteSpace(contents)
            ? null
            : RawReader<ThemeRaw>.ReadJson(Encoding.UTF8.GetBytes(contents));

        return root as IRawTheme
            ?? throw new InvalidDataException("The theme holds no JSON object at its root.");
    }
}
