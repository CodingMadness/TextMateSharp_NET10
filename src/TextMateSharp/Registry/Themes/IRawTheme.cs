using System;
using System.Collections.Generic;
using TextMateSharp.Themes;

namespace TextMateSharp.Registry.Themes;

public interface IRawTheme
{
    ReadOnlyMemory<char>? Name { get; }
    ReadOnlyMemory<char>? Include { get; }
    ICollection<IRawThemeSetting>? Settings { get; }
    ICollection<IRawThemeSetting>? TokenColors { get; }
    ICollection<KeyValuePair<string,object?>>? GuiColors { get; }
}
