using System;
using System.Collections.Generic;
using System.Linq;

namespace TextMateSharp.Themes;

public class ColorMap
{

    private int _lastColorId = 0;
    private readonly Dictionary<string /* color */, int /* ID color */ > _color2id = [];

    public int GetId(ReadOnlyMemory<char>? color)
    {
        if (color is not { } value)
        {
            return 0;
        }
        var key = value.ToString().ToUpper();
        if (_color2id.TryGetValue(key, out var id))
        {
            return id;
        }
        id = ++_lastColorId;
        _color2id[key] = id;
        return id;
    }

    public ReadOnlyMemory<char>? GetColor(int id)
    {
        foreach (var color in _color2id.Keys)
        {
            if (_color2id[color] == id)
            {
                return color.AsMemory();
            }
        }
        return null;
    }

    public StringList Colors => [.. _color2id.Keys.Select(color => color.AsMemory())];

    public override int GetHashCode()
    {
        return _color2id.GetHashCode() + _lastColorId.GetHashCode();
    }

    public bool equals(object? obj)
    {
        if (this == obj)
        {
            return true;
        }
        if (obj == null)
        {
            return false;
        }
        if (GetType() != obj.GetType())
        {
            return false;
        }
        var other = (ColorMap)obj;
        return Equals(_color2id, other._color2id) && _lastColorId == other._lastColorId;
    }
}
