using TextMateSharp.Grammars;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Grammars;

// A grammar defined by a .tmLanguage file
internal sealed class TextMateGrammar(string scopeName, IRawGrammar definition, GrammarContext context)
    : Grammar(scopeName, context)
{
    protected override IRawGrammar CreateDefinition() => definition;
}
