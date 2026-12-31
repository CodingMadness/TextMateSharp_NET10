using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using DotNext;
using DotNext.Buffers;

namespace TextMateSharp.Helpers;

public readonly record struct Distance
{
    public int Start { get; }
    public int End { get; }
    public int SourceLength { get; }
    public int Width => End - Start;

    public Distance(Range range, int sourceLength)
    {
        if (sourceLength < 0)
            throw new ArgumentOutOfRangeException(nameof(sourceLength));

        (int offset, int length) = range.GetOffsetAndLength(sourceLength);
        Start = offset;
        End = offset + length;
        SourceLength = sourceLength;
    }

    public Distance(int start, int end, int sourceLength)
    {
        if (sourceLength < 0)
            throw new ArgumentOutOfRangeException(nameof(sourceLength));
        if ((uint)start > (uint)sourceLength)
            throw new ArgumentOutOfRangeException(nameof(start));
        if (end < start || (uint)end > (uint)sourceLength)
            throw new ArgumentOutOfRangeException(nameof(end));

        Start = start;
        End = end;
        SourceLength = sourceLength;
    }

    public Distance? GetSlice(int offset, int length)
    {
        if (offset < 0 || length < 0)
            return null;
            
        int start = checked(Start + offset);
        int end = checked(start + length);

        if (start > End || end > End)
            return null;
            //throw new ArgumentOutOfRangeException(nameof(length), "Slice is outside this distance.");

        return new Distance(start, end, SourceLength);
    }

    public bool? TryIntersect(Distance other, out Distance? slice)
    {
        if (SourceLength != other.SourceLength)
        {
            slice = null;
            return null;
        }
        // throw new ArgumentException("Distances are resolved against different sources.", nameof(other));

        int start = Math.Max(Start, other.Start);
        int end = Math.Min(End, other.End);
        if (start >= end)
        {
            slice = default;
            return false;
        }

        slice = new Distance(start, end, SourceLength);
        return true;
    }

    public bool? Overlaps(Distance other)
    {
        if (SourceLength != other.SourceLength)
        {
            return null;
            // throw new ArgumentException("Distances are resolved against different sources.", nameof(other));
        }

        return Start < other.End && other.Start < End;
    }

    public int? OverlapLength(Distance other)
    {
        var result = Overlaps(other);
        if (result is not null && !(bool)result)
            return null;

        return Math.Min(End, other.End) - Math.Max(Start, other.Start);
    }

    public bool Contains(int index) => (uint)(index - Start) < (uint)Width;

    public bool? Contains(Distance other)
    {
        if (SourceLength != other.SourceLength)
        {
            return null;
            // throw new ArgumentException("Distances are resolved against different sources.", nameof(other));
        }

        var result = other.Start >= Start && other.End <= End;
        return result;
    }

    public Distance Shift(int delta) =>
        new(checked(Start + delta), checked(End + delta), SourceLength);

    public Range ToRange() => Start..End;

    public static Distance FromLength(int start, int length, int sourceLength)
    {
        // if (length < 0)
        //     throw new ArgumentOutOfRangeException(nameof(length));
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 0);
        return new Distance(start, checked(start + length), sourceLength);
    }
    
    public static Distance operator +(Distance self, int lengthDelta) =>
        new(self.Start, checked(self.End + lengthDelta), self.SourceLength);

    public static Distance operator -(Distance self, int lengthDelta) =>
        new(self.Start, checked(self.End - lengthDelta), self.SourceLength);

    public override string ToString() =>
        $"{{Start: {Start}, End: {End}, SourceLength: {SourceLength}}}";
}

public readonly ref struct SpanSwapInfo<T>
{
    public ReadOnlySpan<T> First { get; }
    public ReadOnlySpan<T> Between { get; }
    public ReadOnlySpan<T> Last { get; }
    public Distance Earlier { get; }
    public Distance Later { get; }

    public int IndexOfFirst => Earlier.Start;
    public int IndexOfLast => Later.Start;
    public bool SameSpan { get; }
    public bool Overlaps { get; }
    public bool Adjacent { get; }
    public bool SeparatedByOne { get; }
    public bool SameLength { get; }
    public bool FirstIsLonger { get; }
    public bool LaterReachesEnd { get; }
    public int LengthDiff { get; }

    public Distance? Longer => SameLength ? null : FirstIsLonger ? Earlier : Later;
    public Distance? Shorter => SameLength ? null : FirstIsLonger ? Later : Earlier;

    public SpanSwapInfo(ReadOnlySpan<T> source, Range x, Range y)
    {
        var left = new Distance(x, source.Length);
        var right = new Distance(y, source.Length);

        if (right.Start < left.Start || (right.Start == left.Start && right.End < left.End))
            (left, right) = (right, left);

        Earlier = left;
        Later = right;
        First = source.Slice(left.Start, left.Width);
        Last = source.Slice(right.Start, right.Width);

        SameSpan = left.Start == right.Start && left.End == right.End;
        var overlapResult = left.Overlaps(right);
        Overlaps = !SameSpan && overlapResult is not null && (bool)overlapResult;
        Adjacent = right.Start == left.End;
        SeparatedByOne = right.Start == left.End + 1;
        SameLength = left.Width == right.Width;
        FirstIsLonger = left.Width > right.Width;
        LengthDiff = right.Width - left.Width;
        LaterReachesEnd = right.End == source.Length;

        Between = right.Start > left.End
            ? source.Slice(left.End, right.Start - left.End)
            : [];
    }
}

/// <summary>
/// This Pool has the following attributes:
///    It checks if the incoming span is already inside the pool to avoid copy and just return back the one inside the pool.
///    It is a recyclable pool, so when end reached it begins from 0 again.
///    It works like a FIRO-Queue(First-In-Random-Out), and gives you back the desired slice at any arbitrary position
///    It gives you only back pushed-in spans nothing new will be created
///    It is a one-time init Pool, meaning you define an initial size as precisely as needed
///    and the Pool will allocate a <example>maximumPushCount *</example> more than that
///  </summary>
///  <typeparam name="T"></typeparam>
public sealed class SpanPool<T> : IDisposable where T : unmanaged, IEquatable<T>
{
    private readonly int _capacity;
    private MemoryOwner<T> _buffer;
    private MemoryOwner<Distance> _slices;
    private int _length, _count;
    private bool _disposed;

    /// <param name="capacity">the total length of the span, if 'maximumPushCount' is set,
    ///  it will allocate: (approxCount * length) * sizeof(T) elements</param>
    public SpanPool(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _capacity = capacity;
        _buffer = new(ArrayPool<T>.Shared, _capacity);
        _slices = new(ArrayPool<Distance>.Shared, _capacity);
    }

    public int Length => _length;

    public int PushCount => _count;

    public ReadOnlySpan<T> Filled
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _buffer.Span[.._length];
        }
    }

    public ReadOnlySpan<T> Push(ReadOnlySpan<T> input, bool reuseExisting = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (input.IsEmpty)
            return [];

        Span<T> buf = _buffer.Span;

        if (reuseExisting)
        {
            int at = buf[.._length].IndexOf(input);
            if (at >= 0) return buf.Slice(at, input.Length);
        }

        if (input.Length > _capacity - _length) throw new InvalidOperationException("Span pool is full.");
        if (!_slices.IsEmpty && _count >= _slices.Length)
            throw new InvalidOperationException("Slice directory is full.");

        input.CopyTo(buf[_length..]); // memmove: overlap-safe, no temp copy needed
        int start = _length;
        _length += input.Length;

        if (!_slices.IsEmpty)
            _slices[_count] = new Distance(start, _length, _capacity);

        _count++;

        return buf.Slice(start, input.Length);
    }

    public ReadOnlySpan<T> Peek(int index)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_slices.IsEmpty) throw new InvalidOperationException("Slices are not tracked.");

        if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));

        Distance d = _slices[index];
        return _buffer.Span.Slice(d.Start, d.Width);
    }

    public void Reset()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _length = _count = 0;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _length = _count = 0;
        _buffer.Dispose(); // called on the field, not a copy
        _slices.Dispose(); // fine on default too
    }
}

public sealed class PooledList<T> : IDisposable
{
    private readonly PoolingArrayBufferWriter<T> _writer;

    public PooledList(int count, ArrayPool<T>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        
        _writer = new PoolingArrayBufferWriter<T>(pool ?? ArrayPool<T>.Shared) {Capacity = count}; 
    }

    public int Count => _writer.WrittenCount;
    public ReadOnlySpan<T> Span => _writer.WrittenMemory.Span;   // invalid after the next Add
    public ReadOnlyMemory<T> Memory => _writer.WrittenMemory;

    public T this[int index]
    {
        get => _writer[index];
        set => _writer[index] = value;
    }

    public void Add(T item) => _writer.Add(item);

    public void Add(ReadOnlySpan<T> items)
    {
        if (items.IsEmpty) 
            return;
        
        items.CopyTo(_writer.GetSpan(items.Length));    // grows if needed
        _writer.Advance(items.Length);                              // internal only
    }

    public void Add(ReadOnlyMemory<T> items) => Add(items.Span);

    public void Add(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        switch (items)
        {
            case T[] a:      Add(a); break;
            case List<T> l:  Add(CollectionsMarshal.AsSpan(l)); break;
            case ICollection<T> c:
                int n = c.Count;
                if (n == 0) break;
                Span<T> dst = _writer.GetSpan(n);
                int i = 0;
                foreach (T x in c) dst[i++] = x;        // no CopyTo(T[]): target is pooled
                _writer.Advance(i);
                break;
            default:
                foreach (T x in items) _writer.Add(x);
                break;
        }
    }

    public void Clear() => _writer.Clear(reuseBuffer: true);   // keeps the buffer
    public void Dispose() => _writer.Dispose();
}