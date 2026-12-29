using System;
using System.Collections.Generic;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Model;

public record TMToken(Index Start, IList<string> Scopes) : ScopeToken(Start, -1, Scopes);