using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TextMateSharp.Internal.Rules;

namespace TextMateSharp.Internal.Types;

public interface IRawRule
{
    [DisallowNull]
    RuleId? Id { get; set; }

    ReadOnlyMemory<char>? Include { get; set; }

    ReadOnlyMemory<char>? Name { get; set; }

    string? ContentName { get; }

    string? Match { get; }

    IRawCaptures? Captures { get; }

    string? Begin { get; }

    [DisallowNull]
    IRawCaptures? BeginCaptures { get; set; }

    string? End { get; }

    string? While { get; }

    IRawCaptures? EndCaptures { get; }

    IRawCaptures? WhileCaptures { get; }

    [DisallowNull]
    ICollection<IRawRule>? Patterns { get; set; }

    [DisallowNull]
    IRawRepository? Repository { get; set; }

    bool ApplyEndPatternLast { get; }
}
