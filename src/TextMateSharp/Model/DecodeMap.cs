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
    public TMTokenDecodeData PrevToken { get; set; } = new(default, []);

    private int lastAssignedId;
    private readonly Dictionary<ReadOnlyMemory<char>, ReadOnlyMemory<int>> _scopeToTokenIds = [];
    private readonly Dictionary<ReadOnlyMemory<char>, int> _tokenToTokenId = [];
    private readonly List<ReadOnlyMemory<char>> _tokenIdToToken = ["".AsMemory()]; // placeholder for index 0
    private const char ScopeSeparator = '.';
    // Index 0 is unused so tokenId can be used directly as the index
    // placeholder for index 0

    public ReadOnlySpan<int> GetTokenIds(string scope)
    {
        _scopeToTokenIds.TryGetValue(scope.AsMemory(), out var tokenIdMemory);
        
        if (Unsafe.IsNullRef(in MemoryMarshal.GetReference(tokenIdMemory.Span)))
        {
            return [];
        }
        
        var scopeMemory = scope.AsMemory();
        int tokenCount = scope.Count(x => x == ScopeSeparator);
        MemoryOwner<int> tokenIDBuffer = new(ArrayPool<int>.Shared, tokenCount); //see for more info: DotNext.Buffers.MemoryOwner<T>

        int tokenIndex = 0;
        int start = 0;
        
        for (var i = 0; i <= scope.Length; i++)
        {
            if (i == scope.Length || scope[i] == ScopeSeparator)
            {
                var length = i - start;
                var token = scopeMemory.Slice(start, length);
                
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
        
        _scopeToTokenIds[scopeMemory] = tokenIDBuffer.Memory;
        return tokenIDBuffer.Span;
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

                result.Append(_tokenIdToToken[i]);
            }
        }
        return result.ToString();
    }
}