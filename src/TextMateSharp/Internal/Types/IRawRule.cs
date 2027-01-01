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

    ReadOnlyMemory<char>? ContentName { get; }

    ReadOnlyMemory<char>? Match { get; }

    IRawCaptures? Captures { get; }

    ReadOnlyMemory<char>? Begin { get; }

    [DisallowNull]
    IRawCaptures? BeginCaptures { get; set; }

    ReadOnlyMemory<char>? End { get; }

    ReadOnlyMemory<char>? While { get; }

    IRawCaptures? EndCaptures { get; }

    IRawCaptures? WhileCaptures { get; }

    [DisallowNull]
    ICollection<IRawRule>? Patterns { get; set; }

    [DisallowNull]
    IRawRepository? Repository { get; set; }

    bool ApplyEndPatternLast { get; }
}
