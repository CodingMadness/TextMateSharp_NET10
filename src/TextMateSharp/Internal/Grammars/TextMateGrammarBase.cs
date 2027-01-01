using System;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Grammars;

// A grammarBase defined by a .tmLanguage file
internal sealed class TextMateGrammarBase(string? scopeName, IRawGrammar definition, GrammarContext context) : GrammarBase(scopeName, context)
{
    protected override IRawGrammar CreateDefinition() => definition;
}
