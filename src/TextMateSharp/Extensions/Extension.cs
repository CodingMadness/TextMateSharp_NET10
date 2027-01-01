using System;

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
                : memory.Slice(start, end - start);
        }
    }

    extension(string src)
    {
        public static bool IsNullOrWhiteSpace(ReadOnlyMemory<char>? other)
        {
            return !(other is not null && !(bool)other?.Span.IsEmpty && !(bool)other?.Span.IsWhiteSpace());
        }
    }
}
