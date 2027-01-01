using System;
using System.Collections.Generic;
using GregsEx;

namespace TextMateSharp.Internal.Oniguruma;

// The patterns one grammarBase's scanners have parsed, by regex source. A grammarBase's rule lists repeat the same sources
// (a rule included in many lists, the \A and \G variants of a list), and parsing is most of the cost of creating a
// scanner. Parsed patterns are immutable, so scanners can share them. Sources from resolved back-references are not
// kept: they change with the text.
internal sealed class OnigPatternCache
{
    private readonly Dictionary<string, OnigurumaPattern?> _patterns = [];
    private readonly object _lock = new();

    internal int Count
    {
        get
        {
            lock (_lock)
            {
                return _patterns.Count;
            }
        }
    }

    // The pattern parsed from source, or null if it is not cached yet or is invalid; isCached tells them apart.
    internal OnigurumaPattern? Get(ReadOnlyMemory<char> source, out bool isCached)
    {
        lock (_lock)
        {
            isCached = _patterns.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(source.Span, out var pattern);
            return pattern;
        }
    }

    // Keeps the pattern parsed from source, or null for an invalid one.
    internal void Add(ReadOnlyMemory<char> source, OnigurumaPattern? pattern)
    {
        lock (_lock)
        {
            _patterns[source.ToString()] = pattern;
        }
    }
}