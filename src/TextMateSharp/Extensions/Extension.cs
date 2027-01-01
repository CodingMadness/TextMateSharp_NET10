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
                : memory[start..end];
        }
    }

    extension(string)
    {
        public static bool IsNullOrWhiteSpace(ReadOnlyMemory<char>? other)
        {
            bool isNull = other is null;

            if (isNull)
            {
                return false;
            }
            var obj = ((ReadOnlyMemory<char>)other).Span;
            if (obj.IsEmpty || obj.IsWhiteSpace())
                return true;
            else
                return false;
        }
    }
}
