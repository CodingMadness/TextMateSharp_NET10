using System;
using System.Collections.Generic;

namespace TextMateSharp.Themes;

public interface IRawTheme
{
    ReadOnlyMemory<char>? Name { get; }
    ReadOnlyMemory<char>? Include { get; }
    ICollection<IRawThemeSetting>? Settings { get; }
    ICollection<IRawThemeSetting>? TokenColors { get; }
    ICollection<KeyValuePair<string,object?>>? GuiColors { get; }
}