using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using DotNext.Buffers;
using TextMateSharp.Helpers;

namespace TextMateSharp.Model;

internal class DecodeMap
{
    public TMTokenDecodeData PrevToken { get; set; } = new([], []);

    private int lastAssignedId;
    private const char ScopeSeparator = '.';
    
    private readonly Dictionary<string, ReadOnlyMemory<int>> _scopeToTokenIds = [];
    private readonly Dictionary<string, int> _tokenToTokenId = [];
    private readonly List<ReadOnlyMemory<char>> _tokenIdToToken = ["".AsMemory()]; // placeholder for Index 0
    // Index 0 is unused so tokenId can be used directly as the Index
    // placeholder for Index 0

    public ReadOnlySpan<int> GetTokenIds(ReadOnlyMemory<char> scope)
    {
        _scopeToTokenIds.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(scope.Span, out var tokenIdMemory);
        
        if (Unsafe.IsNullRef(in MemoryMarshal.GetReference(tokenIdMemory.Span)))
        {
            return [];
        }
        
        var scopeSpan = scope.Span;
        int tokenCount = scopeSpan.Count(ScopeSeparator);
        MemoryOwner<int> tokenIDBuffer = new(ArrayPool<int>.Shared, tokenCount); //see for more info: DotNext.Buffers.MemoryOwner<T>

        int tokenIndex = 0;
        int start = 0;
        
        for (var i = 0; i <= scope.Length; i++)
        {
            if (i == scope.Length || scopeSpan[i] == ScopeSeparator)
            {
                var length = i - start;
                var token = scope.Slice(start, length);
                
                if (!_tokenToTokenId.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(token.Span, out var tokenId))
                {
                    tokenId = ++lastAssignedId;
                    _tokenToTokenId[token.ToString()] = tokenId;
                    _tokenIdToToken.Add(token);
                }

                tokenIDBuffer[tokenIndex++] = tokenId;
                start = i + 1;
            }
        }
        
        _scopeToTokenIds[scope.ToString()] = tokenIDBuffer.Memory;
        return tokenIDBuffer.Span;
    }

    public ReadOnlyMemory<char> GetToken(Dictionary<int, bool> tokenMap)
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

                result.Append(_tokenIdToToken[i]);
            }
        }
        return result.ToString().AsMemory();
    }
}