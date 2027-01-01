using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using DotNext;
using DotNext.Buffers;

namespace TextMateSharp.Extensions;

public static class Extension
{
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

    extension(StringBuilder sb)
    {
        public Span<char> AsSpan()
        {
            Span<char> mutableSpan = [];

            foreach (var chunk in sb.GetChunks())
            {
                var span = chunk.Span;
                mutableSpan = MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(span), span.Length);
            }
            return mutableSpan;
        }
    }

    extension(string)
    {
        public static bool IsNullOrEmpty([NotNullWhen(false)] ReadOnlyMemory<char>? other) =>
            other is not { IsEmpty: false };

        public static bool IsNullOrWhiteSpace([NotNullWhen(false)] ReadOnlyMemory<char>? other) =>
            other is not { } value || value.Span.IsWhiteSpace();
    }
}
