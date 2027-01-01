using System;
using System.Diagnostics.CodeAnalysis;
using DotNext;

namespace TextMateSharp.Extensions;

public static class Extension
{
    extension<T>(ReadOnlyMemory<T> memory)
    {
        public ReadOnlyMemory<T> SliceRange(int start, int end)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(start);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(end, memory.Length);
            return start > end
                ? throw new ArgumentOutOfRangeException(nameof(start))
                : memory[start..end];
        }
    }

    // ReadOnlyMemory<char>.Equals compares the reference and the range, not the text: these compare the text, ordinally
    extension(ReadOnlyMemory<char> memory)
    {
        // public bool ContentEquals(ReadOnlyMemory<char> other) => memory.Span.SequenceEqual(other.Span);
        public bool ContentEquals(ReadOnlyMemory<char> other) => memory.Span.BitwiseEquals(other.Span);
        public bool ContentEquals(ReadOnlySpan<char> other) => memory.Span.BitwiseEquals(other);
    }

    extension(ReadOnlyMemory<char>? memory)
    {
        public bool ContentEquals(ReadOnlyMemory<char>? other) =>
            memory is { } left
                ? other is { } right && left.Span.SequenceEqual(right.Span)
                : other is null;
    }

    extension(StringList list)
    {
        public int IndexOfContent(ReadOnlyMemory<char> value)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Span.SequenceEqual(value.Span))
                    return i;
            }
            return -1;
        }

        public bool ContainsContent(ReadOnlyMemory<char> value) => list.IndexOfContent(value) >= 0;
    }

    extension(string)
    {
        public static bool IsNullOrEmpty([NotNullWhen(false)] ReadOnlyMemory<char>? other) =>
            other is not { IsEmpty: false };

        public static bool IsNullOrWhiteSpace([NotNullWhen(false)] ReadOnlyMemory<char>? other) =>
            other is not { } value || value.Span.IsWhiteSpace();
    }
}
