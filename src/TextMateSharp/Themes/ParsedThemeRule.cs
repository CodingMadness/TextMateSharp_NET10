using System.Collections.Generic;
using System.Linq;

namespace TextMateSharp.Themes;

public record ParsedThemeRule(
    string? Name,
    string Scope,
    List<string>? ParentScopes,
    int Index,
    FontStyle FontStyle,
    string? Foreground,
    string? Background)
{
    // public override string ToString()
    // {
    //     return "ParsedThemeRule [Scope=" + Scope + ", ParentScopes=" + string.Join(", ", ParentScopes ?? []) + ", Index=" + Index
    //            + ", FontStyle=" + FontStyle + ", Foreground=" + Foreground + ", Background=" + Background + "]";
    // }
}