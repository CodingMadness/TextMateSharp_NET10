using System.Collections.Generic;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Rules;

namespace TextMateSharp.Internal.Matcher;

internal sealed record MatchInjectionsResult(IList<OnigCaptureIndex> CaptureIndices, RuleId MatchedRuleId, bool IsProrityMatch) 
    : MatchResult(CaptureIndices, MatchedRuleId);
 