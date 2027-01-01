using System;
using System.Collections.Generic;

namespace TextMateSharp.Model;

public readonly record struct TMTokenDecodeData(StringList Scopes, Dictionary<int, Dictionary<int, bool>> ScopeTokensMaps);

