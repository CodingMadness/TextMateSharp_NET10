using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Matcher;

public sealed record PriorityBasedMatcher<T>(Func<T, bool> Matcher, InjectionPriority Priority);
