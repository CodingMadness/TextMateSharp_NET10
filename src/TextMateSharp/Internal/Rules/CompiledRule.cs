using System.Collections.Generic;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Rules;

public sealed record CompiledRule(OnigScanner Scanner, IList<RuleId> Rules);