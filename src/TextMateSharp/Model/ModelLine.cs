using System.Collections.Generic;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Model;

public class ModelLine
{
    public bool IsInvalid { get; set; } = true;
    public IStateStack? State { get; set; }
    public IList<ScopeToken>? Tokens { get; set; }

    // Bumped on every invalidation, under TMModel's lock, so a tokenizer run can tell
    // that the line was invalidated after the run started on it
    internal int Version { get; set; }

    public void ResetTokenizationState()
    {
        State = null;
        Tokens = null;
    }
}