namespace TextMateSharp.Themes;

public interface IRawThemeSetting
{
    string? Name { get; }

    object? Scope { get; }

    IThemeSetting? Setting { get; }
}