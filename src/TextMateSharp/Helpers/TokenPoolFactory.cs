using DotNext.Buffers;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Helpers;

public static class TokenPoolFactory
{
   public static PoolingArrayBufferWriter<TToken> Create<TToken>(int capacity) where TToken : IToken
   {
       return new() { Capacity = capacity };
   }
}
