using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Types;

public interface IRawCaptures : IEnumerable<ReadOnlyMemory<char>>
{
    IRawRule? GetCapture(ReadOnlyMemory<char> captureId);
}