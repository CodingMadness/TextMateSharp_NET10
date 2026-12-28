using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TextMateSharp.Internal.Parser;

public abstract class PListObject
{

    public PListObject? parent;
    private readonly List<object?>? arrayValues;
    private readonly Dictionary<string, object?>? mapValues;

    private string? lastKey;

    public PListObject(PListObject? parent, bool valueAsArray)
    {
        this.parent = parent;
        if (valueAsArray)
        {
            arrayValues = new List<object?>();
            mapValues = null;
        }
        else
        {
            arrayValues = null;
            mapValues = CreateRaw();
        }
    }

    public string? GetLastKey()
    {
        return lastKey;
    }

    public void SetLastKey(string? lastKey)
    {
        this.lastKey = lastKey;
    }

    public void AddValue(object? value)
    {
        if (IsValueAsArray())
        {
            arrayValues.Add(value);
        }
        else
        {
            // PList refuses a value that has no key
            mapValues[GetLastKey()!] = value;
        }
    }

    [MemberNotNullWhen(true, nameof(arrayValues))]
    [MemberNotNullWhen(false, nameof(mapValues))]
    public bool IsValueAsArray()
    {
        return arrayValues != null;
    }

    public object GetValue()
    {
        if (IsValueAsArray())
        {
            return arrayValues;
        }
        return mapValues;
    }

    protected abstract Dictionary<string, object?> CreateRaw();
}