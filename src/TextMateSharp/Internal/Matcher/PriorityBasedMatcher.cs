using System;
using System.Collections.Generic;

namespace TextMateSharp.Internal.Matcher;

public sealed record PriorityBasedMatcher<T>(Func<T, bool> Matcher, int Priority);
