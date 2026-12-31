using System;
using System.Collections.Generic;

namespace TextMateSharp.Model;

public readonly record struct TMTokenDecodeData(IList<string> Scopes, Dictionary<int, Dictionary<int, bool>> ScopeTokensMaps);

