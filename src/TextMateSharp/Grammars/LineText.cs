using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using CommunityToolkit.HighPerformance.Helpers;
using DotNext.Runtime;
using TextMateSharp.Helpers;

namespace TextMateSharp.Grammars;

/// <summary>
/// A span-union which wraps: string, span of char, memory of char
/// </summary>
public readonly struct LineText : IEquatable<LineText>, IEqualityOperators<LineText, LineText, bool>
{
    private readonly ReadOnlyMemory<char> _memory;
    
    private LineText(ReadOnlyMemory<char> memory)
    {
        _memory = memory;
    }

    private LineText(string text)
    {
        _memory = text.AsMemory();
    }

    public ReadOnlyMemory<char> Memory => _memory;

    public int Length => _memory.Length;

    public bool IsEmpty => _memory.IsEmpty;
    
    public static implicit operator LineText(string text) => new(text);

    public static implicit operator LineText(ReadOnlyMemory<char> memory) => new(memory);

    public static implicit operator ReadOnlyMemory<char>(LineText lineText) => lineText._memory;
    
    public bool Equals(LineText other)
    {
        return false;
    }

    public static bool operator ==(LineText left, LineText right) => left.Equals(right);

    public static bool operator !=(LineText left, LineText right) => !left.Equals(right);
    
    public override string ToString() => _memory.Span.ToString();
    
    public override bool Equals(object? obj)
    {
        return obj is LineText other && Equals(other);
    }

    public override int GetHashCode()
    {
        //this should work! it is a function inside "CommunityToolkit.HighPerformance" but for some reason it is not recognized, investigate later!
        //return HashCode.Combine(Memory.Span);
        return -1;
    }
}