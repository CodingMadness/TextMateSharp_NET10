using System;
using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using DotNext;
using DotNext.Buffers;
using DotNext.Runtime;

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
    
    public Distance GetSlice(int offset, int length)
    {
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));
        if (length < 0)
            throw new ArgumentOutOfRangeException(nameof(length));

        int start = checked(Start + offset);
        int end = checked(start + length);
        
        if (start > End || end > End)
            throw new ArgumentOutOfRangeException(nameof(length), "Slice is outside this distance.");

        return new Distance(start, end, SourceLength);
    }

    public bool TryIntersect(Distance other, out Distance slice)
    {
        if (SourceLength != other.SourceLength)
            throw new ArgumentException("Distances are resolved against different sources.", nameof(other));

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

    public bool Overlaps(Distance other)
    {
        if (SourceLength != other.SourceLength)
            throw new ArgumentException("Distances are resolved against different sources.", nameof(other));

        return Start < other.End && other.Start < End;
    }

    public int OverlapLength(Distance other)
    {
        if (!Overlaps(other))
            return 0;

        return Math.Min(End, other.End) - Math.Max(Start, other.Start);
    }

    public bool Contains(int index) => (uint)(index - Start) < (uint)Width;

    public bool Contains(Distance other) =>
        SourceLength == other.SourceLength && other.Start >= Start && other.End <= End;

    public Distance Shift(int delta) =>
        new(checked(Start + delta), checked(End + delta), SourceLength);

    public Range ToRange() => Start..End;

    public static Distance operator +(Distance self, int lengthDelta) =>
        new(self.Start, checked(self.End + lengthDelta), self.SourceLength);

    public static Distance FromLength(int start, int length, int sourceLength)
        {
            if (length < 0)
                throw new ArgumentOutOfRangeException(nameof(length));
    
            return new Distance(start, checked(start + length), sourceLength);
        }
    
    public static Distance operator -(Distance self, int lengthDelta) =>
        new(self.Start, checked(self.End - lengthDelta), self.SourceLength);

    public override string ToString() =>
        $"{{Start: {Start}, End: {End}, SourceLength: {SourceLength}}}";
}

public readonly ref struct SpanInfo<T>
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

    public SpanInfo(ReadOnlySpan<T> source, Range x, Range y)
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
        Overlaps = !SameSpan && left.Overlaps(right);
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
///   * It checks if the incoming span is already inside the pool to avoid copy and just return back the one inside the pool.
///   * It is a recyclable pool, so when end reached it begins from 0 again.
///   * It works like a FIRO-Queue(First-In-Random-Out), and gives you back the desired slice at any arbitrary position
///   * It gives you only back pushed-in spans nothing new will be created
///   * It is a one-time init Pool, meaning you define an initial size as precisely as needed
///     and the Pool will allocate a maximumPushCount more than that
///  </summary>
///  <typeparam name="T"></typeparam>
/// <param name="length">the total length of the span, if 'maximumPushCount' is set,
///  it will allocate: (approxCount * length) * sizeof(T) elements</param>
public struct SpanPool<T>(int length, int? sliceCount2Track) : IDisposable where T : unmanaged, IEquatable<T>
{
    private MemoryOwner<T> _content = new(ArrayPool<T>.Shared, length);

    private readonly MemoryOwner<Distance>? _ContentSlices
        = sliceCount2Track is not null ? new(ArrayPool<Distance>.Shared, (int)sliceCount2Track) : null;

    private int _enQCharIdx, _currLogLen;

    /// <summary>
    /// The amount of times a Push(span) has been made
    /// </summary>
    private int PushCount { get; set; }

    /// <summary>
    /// This one is only for internal use, like for performance-based algorithms,
    /// which shall skip a lot of checks, since they are not needed for certain scenarios!
    /// </summary>
    /// <param name="items"></param>
    /// <returns></returns>
    internal ReadOnlySpan<T> CorePush(ReadOnlySpan<T> items)
    {
        var span = _content.Span;
        //copy the new span into the pool and update members.
        _currLogLen = items.Length;
        var fullItemsCopy = span.Slice(_enQCharIdx, _currLogLen);
        items.CopyTo(fullItemsCopy);
        _enQCharIdx += _currLogLen;
        return fullItemsCopy;
    }

    /// <summary>
    /// Enqueues a span into the message pool and
    /// gives you back the span from the pool
    /// </summary>
    /// <param name="input"></param>
    /// <param name="ignoreSeparatorChars">notes if the user actually do not want any delimiters in his span</param>
    /// <returns></returns>
    public ReadOnlySpan<T> Push(ReadOnlySpan<T> input, bool ignoreSeparatorChars = false)
    {
        //check if we are already at Max or the current "items" is already in the span, if so, just return back the one from the pool!
        // if (_Infos.Span[_pushCount].hash == items.BitwiseHashCode())
        //     return ReadOnlySpan<T>.Empty;
        var entireSpan = _content.Span;

        if (EndReached)
            return [];

        //check if the current "items" is only a slice of what is already in the pool
        //OR if the current pool is only a slice of "items"
        if (_enQCharIdx > 0 || ignoreSeparatorChars)
        {
            var withoutEmpties = _content.Span.TrimLength(_enQCharIdx);

            if (entireSpan.IndexOf(input) != -1)
                return withoutEmpties;

            if (input.LastIndexOf(withoutEmpties) != -1)
                input = input[withoutEmpties.Length..];
        }

        //we save here the '_enQCharIdx' before it was pushed in, because we need that snapshot for later "Peeks()";
        int first = _enQCharIdx;
        var copyOfPoolSlice = CorePush(input);

        if (_ContentSlices is not null)
        {
            Distance spanInfo = new(first..(first + _currLogLen), entireSpan.Length);
            ((MemoryOwner<Distance>)_ContentSlices)[PushCount++] = spanInfo;
        }

        //now we push as well the updated length so we basically pushed a '(int start, int length)'
        return copyOfPoolSlice;
    }

    /// <summary>
    /// Gives you back a slice within the buffer based on <param name="index"></param>
    /// if 'sliceCount2Track' is not null otherwise throws not supported exception
    /// </summary>
    /// <returns>The Span based on <param name="index"></param></returns>
    public ReadOnlySpan<T> Peek(int index)
    {
        if (PushCount == 0)
            return [];

        if (_ContentSlices is null)
            throw new NotSupportedException("Since we do not care about the internal positioning of " +
                                            "our pushed-slices/spans, you make a statement that you don't want to get these spans in any order back" +
                                            "bur rather you want to get back the last pushed");

        var slice = ((MemoryOwner<Distance>)_ContentSlices)[index];
        return _content.Span[slice.ToRange()];
    }

    public readonly ReadOnlySpan<T> GetEntirePool() => _content.Span;

    private readonly bool EndReached => _enQCharIdx == _content.Length;

    private void Flush()
    {
        _enQCharIdx = 0;
        PushCount = 0;
    }

    public void Dispose()
    {
        Flush();
        _content.Dispose();
    }
}

/// <summary>
/// Non-ref struct wrapper around ROS in order to store in non-ref structs
/// </summary>
/// <param name="data"></param>
/// <typeparam name="T"></typeparam>
public readonly struct ReadOnlyView<T>(in ReadOnlySpan<T> data)
{
    //wraps "ref char _reference" from ReadOnlySpan<char> because I cannot use ref in non-ref struct
    private readonly ReadOnlyValueReference<T> _first = new(in MemoryMarshal.GetReference(data));

    public int Length { get; } = data.Length;

    public ref readonly T First => ref _first.Value;

    public static implicit operator ReadOnlySpan<T>(ReadOnlyView<T> wrapper)
        => MemoryMarshal.CreateReadOnlySpan(in wrapper.First, wrapper.Length);

    public ReadOnlySpan<T> AsSpan() => this;

    public static implicit operator ReadOnlyView<T>(scoped in ReadOnlySpan<T> wrapper) => new(wrapper);
    public static implicit operator ReadOnlyView<T>(scoped in Span<T> wrapper) => new(wrapper);
    public override string ToString() => AsSpan().ToString();

    public ref readonly T GetPinnableReference() => ref _first.GetPinnableReference();
}