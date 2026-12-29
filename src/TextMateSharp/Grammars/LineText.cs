using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using CommunityToolkit.HighPerformance.Helpers;
using DotNext.Runtime;
using TextMateSharp.Extensions;

namespace TextMateSharp.Grammars;

/// <summary>
/// A span-union which wraps: string, span of char, memory of char
/// </summary>
public readonly struct LineText : IEquatable<LineText>, IEqualityOperators<LineText, LineText, bool>
{
    private readonly ReadOnlyMemory<char> _memory;
    private readonly ReadOnlyValueReference<char> _actualSpan;
    private readonly int TextLength;

    public ReadOnlySpan<char> Data => _memory.IsEmpty ? _actualSpan.AsSpan(TextLength) : _memory.Span;
    
    private LineText(ReadOnlyValueReference<char> actualSpan, int textLength)
    {
        _actualSpan = actualSpan;
        TextLength = textLength;
    }
    
    private LineText(ReadOnlyMemory<char> memory)
    {
        _memory = memory;
        TextLength = memory.Length;
    }

    private LineText(string text)
    {
        _memory = text.AsMemory();
        TextLength = text.Length;
    }

    public ReadOnlyMemory<char> Memory => _memory;

    public int Length => _memory.Length;

    public bool IsEmpty => _memory.IsEmpty;

    public static implicit operator LineText(ReadOnlySpan<char> text) => new(text.AsValueRef(), text.Length);
    
    public static implicit operator LineText(string text) => new(text);

    public static implicit operator LineText(ReadOnlyMemory<char> memory) => new(memory);

    public static implicit operator ReadOnlyMemory<char>(LineText lineText) => lineText._memory;
    
    public static implicit operator ReadOnlySpan<char>(LineText lineText) => lineText._actualSpan;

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
        return HashCode.Combine(Memory.Span);
    }
}