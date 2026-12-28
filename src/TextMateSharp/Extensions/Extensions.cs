global using PooledTokens = DotNext.Buffers.PoolingArrayBufferWriter<TextMateSharp.Grammars.IToken>;
global using PooledDelegates = DotNext.Buffers.PoolingArrayBufferWriter<System.Func<System.Collections.Generic.IList<string>, bool>>;
using System;
using System.Collections.Generic;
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
        public bool HasMetaData(int metaData, Index current) => tokens.Count > 0 && tokens[current].Start.Value == metaData;
        
        public void AddAll(ReadOnlySpan<IToken> tokensAsSpan)
        {
            foreach (var token in tokensAsSpan)
            {
                tokens.Add(token);
            }
        }
    }
}
