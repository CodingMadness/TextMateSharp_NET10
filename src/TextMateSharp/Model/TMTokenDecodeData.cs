using System;
using System.Collections.Generic;

namespace TextMateSharp.Model;

public readonly record struct TMTokenDecodeData(ReadOnlyMemory<char> Scopes, Dictionary<int, Dictionary<int, bool>> ScopeTokensMaps);

