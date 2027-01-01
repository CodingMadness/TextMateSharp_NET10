using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using DotNext;
using DotNext.Buffers;

namespace TextMateSharp.Extensions;

public static partial class Extension
{
    [GeneratedRegex(@"[#][0-9A-Fa-f]{6}\b")]
    private static partial Regex HexMatcher();

    extension(string str)
    {
        public static bool IsNullOrEmpty([NotNullWhen(false)] ReadOnlyMemory<char>? other) =>
            other is not { IsEmpty: false };

        public static bool IsNullOrWhiteSpace([NotNullWhen(false)] ReadOnlyMemory<char>? other) =>
            other is not { } value || value.Span.IsWhiteSpace();
    }

    // ReadOnlyMemory<char>.Equals compares the reference and the range, not the text: these compare the text, ordinally
    extension(ReadOnlyMemory<char> memory)
    {
        // public bool ContentEquals(ReadOnlyMemory<char> other) => memory.Span.SequenceEqual(other.Span);
        public bool ContentEquals(ReadOnlyMemory<char> other) => memory.Span.BitwiseEquals(other.Span);
        public int ContentCompare(ReadOnlyMemory<char> other) => memory.Span.BitwiseCompare(other.Span);
        public bool ContentEquals(ReadOnlySpan<char> other) => memory.Span.BitwiseEquals(other);

        public bool ContentEquals(ReadOnlyMemory<char>? other) =>
            memory is { } left
                ? other is { } right && left.Span.SequenceEqual(right.Span)
                : other is null;

        public bool IsHex() => HexMatcher().IsMatch(memory.Span);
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

        public int CompareStringList(StringList? b) =>
        ReferenceEquals(list, b) ? 0 : list is null ? -1 : b is null ? 1 :
        CollectionsMarshal.AsSpan((List<string>)list).SequenceCompareTo(CollectionsMarshal.AsSpan((List<string>)b), StringComparer.Ordinal);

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
}

