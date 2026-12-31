using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;

namespace TextMateSharp.Model;

/// <summary>
/// Represents a TextMate model that manages tokenization of a document.
/// The model coordinates between the document content and the grammarBase to produce tokens.
/// Implementations of this interface also implement <see cref="IDisposable"/>
/// and must properly dispose of any resources they hold.
/// </summary>
public interface ITMModel : IDisposable
{
    /// <summary>
    /// Gets or sets the grammarBase used for tokenization, or null if no grammarBase is set.
    /// Changing the grammarBase will invalidate existing tokens and trigger re-tokenization.
    /// </summary>
    GrammarBase? Grammar { get; set; }

    /// <summary>
    /// Registers a listener to be notified when tokens change in the model.
    /// </summary>
    /// <param Name="listener">The listener to receive token change notifications.</param>
    void AddModelTokensChangedListener(IModelTokensChangedListener listener);

    /// <summary>
    /// Removes a previously registered token change listener.
    /// </summary>
    /// <param Name="listener">The listener to remove.</param>
    void RemoveModelTokensChangedListener(IModelTokensChangedListener listener);

    /// <summary>
    /// Gets the tokens for a specific line.
    /// </summary>
    /// <param Name="line">The zero-based line Index.</param>
    /// <returns>A list of tokens for the specified line, or null if the line has not been tokenized yet.</returns>
    IList<ScopeToken>? GetLineTokens(int line);

    /// <summary>
    /// Forces immediate tokenization of a specific line, bypassing the Background tokenization queue.
    /// Use this when you need tokens for a line immediately (e.g., for visible lines in the viewport).
    /// </summary>
    /// <param Name="lineIndex">The zero-based Index of the line to tokenize.</param>
    void ForceTokenization(int lineIndex);
}