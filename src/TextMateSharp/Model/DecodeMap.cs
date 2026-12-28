using System;
using System.Collections.Generic;
using System.Text;

namespace TextMateSharp.Model;

class DecodeMap
{
    public TMTokenDecodeData PrevToken { get; set; }

    private int lastAssignedId;
    private readonly Dictionary<string /* scope */, int[] /* ids */ > _scopeToTokenIds;
    private readonly Dictionary<string /* token */, int/* id */ > _tokenToTokenId;
    private readonly List<string> _tokenIdToToken;
    private const char ScopeSeparator = '.';

    public DecodeMap()
    {
        PrevToken = new TMTokenDecodeData(Array.Empty<string>(), new Dictionary<int, Dictionary<int, bool>>());

        lastAssignedId = 0;
        _scopeToTokenIds = new Dictionary<string, int[]>();
        _tokenToTokenId = new Dictionary<string, int>();

        // Index 0 is unused so tokenId can be used directly as the index
        _tokenIdToToken = new List<string>
        {
            string.Empty // placeholder for index 0
        };
    }

    public int[] getTokenIds(string scope)
    {
        _scopeToTokenIds.TryGetValue(scope, out var tokens);
        if (tokens != null)
        {
            return tokens;
        }

        var scopeSpan = scope.AsSpan();

        var tokenCount = 1;
        for (var i = 0; i < scopeSpan.Length; i++)
        {
            if (scopeSpan[i] == ScopeSeparator)
            {
                tokenCount++;
            }
        }

        tokens = new int[tokenCount];

        var tokenIndex = 0;
        var start = 0;
        for (var i = 0; i <= scopeSpan.Length; i++)
        {
            if (i == scopeSpan.Length || scopeSpan[i] == ScopeSeparator)
            {
                var length = i - start;
                var token = scope.Substring(start, length);

                if (!_tokenToTokenId.TryGetValue(token, out var tokenId))
                {
                    tokenId = ++lastAssignedId;
                    _tokenToTokenId[token] = tokenId;
                    _tokenIdToToken.Add(token);
                }

                tokens[tokenIndex] = tokenId;
                tokenIndex++;

                start = i + 1;
            }
        }

        _scopeToTokenIds[scope] = tokens;
        return tokens;
    }

    public string GetToken(Dictionary<int, bool> tokenMap)
    {
        var result = new StringBuilder();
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