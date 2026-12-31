using System.Collections.Generic;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Rules;

namespace TextMateSharp.Internal.Matcher;

internal record MatchResult(IList<OnigCaptureIndex> CaptureIndexes, RuleId MatchedRuleId);