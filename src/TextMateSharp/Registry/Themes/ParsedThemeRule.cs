using System;

namespace TextMateSharp.Themes;

public record ParsedThemeRule(
    ReadOnlyMemory<char>? Name,
    ReadOnlyMemory<char> Scope,
    StringList? ParentScopes,
    int Index,
    FontStyle FontStyle,
    ReadOnlyMemory<char>? Foreground,
    ReadOnlyMemory<char>? Background)
{
    // public override string ToString()
    // {
    //     return "ParsedThemeRule [Scope=" + Scope + ", ParentScopes=" + string.Join(", ", ParentScopes ?? []) + ", Index=" + Index
    //            + ", FontStyle=" + FontStyle + ", Foreground=" + Foreground + ", Background=" + Background + "]";
    // }
}