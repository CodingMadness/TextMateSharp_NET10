namespace TextMateSharp.Themes;

public interface IThemeSetting
{
    object? FontStyle { get; }

    string? Background { get; }

    string? Foreground { get; }
}