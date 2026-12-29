using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using CommunityToolkit.HighPerformance;
using DotNext.Buffers;
using DotNext.Runtime;
using DotNext.Runtime.InteropServices;
using TextMateSharp.Extensions;

namespace TextMateSharp.Model;

internal class DecodeMap
{
    public TMTokenDecodeData PrevToken { get; set; } = new([], []);

    private int lastAssignedId = 0;
    private readonly Dictionary<CharSpan, IntSpan> _scopeToTokenIds = [];
    private readonly Dictionary<CharSpan, int > _tokenToTokenId = [];
    private readonly List<CharSpan> _tokenIdToToken = ["".AsSpan().AsValueRef()]; // placeholder for index 0
    private const char ScopeSeparator = '.';
    // Index 0 is unused so tokenId can be used directly as the index
    // placeholder for index 0

    public ReadOnlySpan<int> getTokenIds(string scope)
    {
        var localReadOnlyCharRef = scope.AsSpan().AsValueRef();
        _scopeToTokenIds.TryGetValue(localReadOnlyCharRef, out var tokenIdSpan);
        
        if (Unsafe.IsNullRef(in tokenIdSpan.Value))
        {
            return tokenIdSpan;
        }
        
        var scopeSpan = scope.AsSpan();

        var tokenCount = scope.Count(x => x == ScopeSeparator);

        const int threshHold = 512 / sizeof(int);
        using SpanOwner<int> tokenIDBuffer = tokenCount <= threshHold
            ? new(stackalloc int[threshHold], tokenCount)
            : new(tokenCount);

        var tokenIndex = 0;
        var start = 0;
        
        for (var i = 0; i <= scopeSpan.Length; i++)
        {
            if (i == scopeSpan.Length || scopeSpan[i] == ScopeSeparator)
            {
                var length = i - start;
                var token = scopeSpan.Slice(start, length).AsValueRef();
                
                if (!_tokenToTokenId.TryGetValue(token, out var tokenId))
                {
                    tokenId = ++lastAssignedId;
                    _tokenToTokenId[token] = tokenId;
                    _tokenIdToToken.Add(token);
                }

                tokenIDBuffer[tokenIndex++] = tokenId;
                start = i + 1;
            }
        }
        tokenIdSpan = tokenIDBuffer.Span.AsValueRef();
        _scopeToTokenIds[localReadOnlyCharRef] = tokenIdSpan;
        return tokenIdSpan;
    }

    public string GetToken(Dictionary<int, bool> tokenMap)
    {
        var result = new StringBuilder(); //I need an initial size for these buffer-like types, like stringBuilder, list, dictionaries and so on!
        var isFirst = true;
        
        for (var i = 1; i <= lastAssignedId; i++)
        {
            if (tokenMap.TryGetValue(i, out var isPresent) && isPresent)
            {
                if (!isFirst)
                {
                    result.Append(ScopeSeparator);
                }
                else
                {
                    isFirst = false;
                }

                result.Append((ReadOnlySpan<char>)_tokenIdToToken[i]);
            }
        }
        return result.ToString();
    }
}