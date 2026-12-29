global using PooledITokens = DotNext.Buffers.PoolingArrayBufferWriter<TextMateSharp.Grammars.IToken>;
global using PooledScopeTokens = DotNext.Buffers.PoolingArrayBufferWriter<TextMateSharp.Grammars.IToken>;
global using PooledDelegates = DotNext.Buffers.PoolingArrayBufferWriter<System.Func<System.Collections.Generic.IList<string>, bool>>;


global using CharSpan = DotNext.Runtime.ReadOnlyValueReference<char>;
global using IntSpan = DotNext.Runtime.ReadOnlyValueReference<int>;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DotNext.Runtime;
using TextMateSharp.Grammars;

namespace TextMateSharp.Extensions;

public static class Extensions
{
    extension<T>(IList<T> list)
    {
        /// <summary>
        /// The '<paramref name="index"/>' defines from WHERE to start and HOW MANY to remove at the same time
        /// </summary>
        /// <param name="index"></param>
        public void RemoveManyFrom(Index index)
        {
            for (int i = 1; i <= index.Value; i++)
            {
                list.RemoveAt(index.IsFromEnd ? list.Count - i : i);
            }
        }
    }

    extension(IList<IToken> tokens)
    {
        public bool HasMetaData(int metaData, Index current) =>
            tokens.Count > 0 && tokens[current].Start.Value == metaData;

        public void CopyFrom(ReadOnlySpan<IToken> tokensAsSpan)
        {
            foreach (var token in tokensAsSpan)
            {
                tokens.Add(token);
            }
        }
    }

    extension<T>(ReadOnlySpan<T> span) where T : unmanaged
    {
        public ReadOnlyValueReference<T> AsValueRef()
        {
            scoped ref readonly var firstItem = ref MemoryMarshal.GetReference(span);
            ReadOnlyValueReference<T> toConvert = new(firstItem, in firstItem);
            return toConvert;
        }
    }
    extension<T>(ReadOnlyValueReference<T> span) where T : unmanaged
    {
        public ReadOnlySpan<T> AsSpan(int length)
        {
            return MemoryMarshal.CreateReadOnlySpan(in span.Value, length);
        }
    }
}