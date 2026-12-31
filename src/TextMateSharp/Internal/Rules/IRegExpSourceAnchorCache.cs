using System;

namespace TextMateSharp.Internal.Rules;

public record RegExpSourceAnchorCache(ReadOnlyMemory<char> A0_G0, ReadOnlyMemory<char> A0_G1, ReadOnlyMemory<char> A1_G0, ReadOnlyMemory<char> A1_G1);