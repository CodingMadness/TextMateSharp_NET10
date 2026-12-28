using System;
using System.Collections.Generic;
using System.Diagnostics;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Matcher;
using TextMateSharp.Internal.Oniguruma;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Internal.Grammars;

internal sealed class LineTokenizer
{
    // A grammar keeps one tokenizer per nesting depth (capture retokenization nests) and reuses it for every line,
    // with its buffers and capture pool: tokenizing is serialized per grammar.
    private Grammar _grammar = null!;
    private ReadOnlyMemory<char> _lineText;
    private bool _isFirstLine;
    private int _linePos;
    private StateStack _stack = null!;
    private LineTokens _lineTokens = null!;
    private int _anchorPosition = -1;
    private bool _stop;
    private int _lineLength;
    private readonly List<LocalStackElement> _localStackBuffer = new();
    private readonly List<WhileStack> _whileRulesBuffer = new();
    private readonly OnigCapturePool _capturePool = new();

    private void Start(Grammar grammar, ReadOnlyMemory<char> lineText,
                       bool isFirstLine, int linePos, StateStack stack,
                       LineTokens lineTokens)
    {
        _grammar = grammar;
        _lineText = lineText;
        _lineLength = lineText.Length;
        _isFirstLine = isFirstLine;
        _linePos = linePos;
        _stack = stack;
        _lineTokens = lineTokens;
        _anchorPosition = -1;
        _stop = false;
        _capturePool.Reset();
    }

    private void Finish()
    {
        // Keep no line, stack or tokens alive between lines.
        _lineText = default;
        _localStackBuffer.Clear();
        _whileRulesBuffer.Clear();
    }

    private TokenizeStringResult Scan(bool checkWhileConditions, TimeSpan timeLimit)
    {
        _stop = false;

        if (checkWhileConditions)
        {
            var whileCheckResult = CheckWhileConditions(_grammar, _lineText, _isFirstLine, _linePos, _stack,
                _lineTokens);
            _stack = whileCheckResult.Stack;
            _linePos = whileCheckResult.LinePos;
            _isFirstLine = whileCheckResult.IsFirstLine;
            _anchorPosition = whileCheckResult.AnchorPosition;
        }

        // The time limit as a Stopwatch timestamp, read once per line rather than as a TimeSpan per scan.
        var started = Stopwatch.GetTimestamp();
        var limitTicks = timeLimit.TotalSeconds * Stopwatch.Frequency;
        var deadline = limitTicks >= long.MaxValue - started ? long.MaxValue : started + (long)limitTicks;
        while (!_stop)
        {
            if (Stopwatch.GetTimestamp() > deadline)
            {
                return new TokenizeStringResult(_stack, true);
            }
            ScanNext(); // potentially modifies linePos && anchorPosition
        }

        return new TokenizeStringResult(_stack, false);
    }

    private void ScanNext()
    {
        _capturePool.Reset();
        var r = MatchRuleOrInjections(_grammar, _lineText, _isFirstLine, _linePos, _stack, _anchorPosition);

        if (r == null)
        {
            // No match
            _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, _lineLength);
            _stop = true;
            return;
        }

        var captureIndices = r.CaptureIndexes;

        if (captureIndices is null)
            ArgumentException.ThrowIfNullOrEmpty(nameof(captureIndices));

        var matchedRuleId = r.MatchedRuleId;

        var hasAdvanced = captureIndices != null && captureIndices.Length > 0
                                                 && captureIndices[0].End > _linePos;

        if (matchedRuleId.Equals(RuleId.END_RULE))
        {
            // We matched the `end` for this rule => pop it
            var poppedRule = (BeginEndRule)_stack.GetRule(_grammar)!;

            /*
             * if (logger.isEnabled()) { logger.log("  popping " + poppedRule.debugName +
             * " - " + poppedRule.debugEndRegExp); }
             */

            _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, captureIndices![0].Start);
            _stack = _stack.WithContentNameScopesList(_stack.NameScopesList!)!;
            HandleCaptures(_grammar, _lineText, _isFirstLine, _stack, _lineTokens, poppedRule.EndCaptures, captureIndices);
            _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, captureIndices[0].End);

            // pop
            StateStack popped = _stack;
            _stack = _stack.Pop()!;
            _anchorPosition = popped.GetAnchorPos();

            if (!hasAdvanced && popped.GetEnterPos() == _linePos)
            {
                // Grammar pushed & popped a rule without advancing
                Debug.WriteLine("[1] - Grammar is in an endless loop - Grammar pushed & popped a rule without advancing");
                // See https://github.com/Microsoft/vscode-textmate/issues/12
                // Let's assume this was a mistake by the grammar author and the
                // intent was to continue in this state
                _stack = popped;

                _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, _lineLength);
                _stop = true;
                return;
            }
        }
        else if (captureIndices != null && captureIndices.Length > 0)
        {
            // We matched a rule!
            var rule = _grammar.GetRule(matchedRuleId)!;

            _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, captureIndices[0].Start);

            StateStack beforePush = _stack;
            // push it on the stack rule
            var scopeName = rule.GetName(_lineText, captureIndices);
            AttributedScopeStack nameScopesList = _stack.ContentNameScopesList?.PushAttributed(scopeName, _grammar)!;

            _stack = _stack.Push(
                matchedRuleId,
                _linePos,
                _anchorPosition,
                captureIndices[0].End == _lineText.Length,
                null,
                nameScopesList,
                nameScopesList);

            if (rule is BeginEndRule beginEndRule)
            {
                HandleCaptures(
                    _grammar,
                    _lineText,
                    _isFirstLine,
                    _stack,
                    _lineTokens,
                    beginEndRule.BeginCaptures,
                    captureIndices);
                _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, captureIndices[0].End);
                _anchorPosition = captureIndices[0].End;

                var contentName = beginEndRule.GetContentName(
                    _lineText,
                    captureIndices);

                var contentNameScopesList = nameScopesList.PushAttributed(
                    contentName,
                    _grammar);

                _stack = _stack.WithContentNameScopesList(contentNameScopesList!)!;

                if (beginEndRule.EndHasBackReferences)
                {
                    _stack = _stack.WithEndRule(
                        beginEndRule.GetEndWithResolvedBackReferences(
                            _lineText,
                            captureIndices));
                }

                if (!hasAdvanced && beforePush.HasSameRuleAs(_stack))
                {
                    // Grammar pushed the same rule without advancing
                    Debug.WriteLine("[2] - Grammar is in an endless loop - Grammar pushed the same rule without advancing");
                    _stack = _stack.Pop()!;
                    _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, _lineLength);
                    _stop = true;
                    return;
                }
            }
            else if (rule is BeginWhileRule beginWhileRule)
            {
                // if (IN_DEBUG_MODE) {
                // console.log(' pushing ' + pushedRule.debugName);
                // }

                HandleCaptures(
                    _grammar,
                    _lineText,
                    _isFirstLine,
                    _stack,
                    _lineTokens,
                    beginWhileRule.BeginCaptures,
                    captureIndices);
                _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, captureIndices[0].End);
                _anchorPosition = captureIndices[0].End;

                var contentName = beginWhileRule.GetContentName(_lineText, captureIndices);
                var contentNameScopesList = nameScopesList.PushAttributed(contentName, _grammar)!;
                _stack = _stack.WithContentNameScopesList(contentNameScopesList)!;

                if (beginWhileRule.WhileHasBackReferences)
                {
                    _stack = _stack.WithEndRule(
                        beginWhileRule.GetWhileWithResolvedBackReferences(_lineText, captureIndices));
                }

                if (!hasAdvanced && beforePush.HasSameRuleAs(_stack))
                {
                    // Grammar pushed the same rule without advancing
                    Debug.WriteLine("[3] - Grammar is in an endless loop - Grammar pushed the same rule without advancing");
                    _stack = _stack.Pop()!;
                    _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, _lineLength);
                    _stop = true;
                    return;
                }
            }
            else
            {
                var matchingRule = (MatchRule)rule;
                // if (IN_DEBUG_MODE) {
                // console.log(' matched ' + matchingRule.debugName + ' - ' +
                // matchingRule.debugMatchRegExp);
                // }

                HandleCaptures(_grammar, _lineText, _isFirstLine, _stack, _lineTokens, matchingRule.Captures,
                    captureIndices);
                _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, captureIndices[0].End);

                // pop rule immediately since it is a MatchRule
                _stack = _stack.Pop()!;

                if (!hasAdvanced)
                {
                    // Grammar is not advancing, nor is it pushing/popping
                    Debug.WriteLine("[4] - Grammar is in an endless loop - Grammar is not advancing, nor is it pushing/popping");
                    _stack = _stack.SafePop();
                    _lineTokens.ProduceFromScopes(_stack.ContentNameScopesList, _lineLength);
                    _stop = true;
                    return;
                }
            }
        }

        if (captureIndices != null && captureIndices.Length > 0 && captureIndices[0].End > _linePos)
        {
            // Advance stream
            _linePos = captureIndices[0].End;
            _isFirstLine = false;
        }
    }

    private MatchResult? MatchRule(Grammar grammar, ReadOnlyMemory<char> lineText, in bool isFirstLine, in int linePos, StateStack stack, in int anchorPosition)
    {
        var rule = stack.GetRule(grammar);

        if (rule == null)
            return null;

        var ruleScanner = rule.Compile(grammar, stack.EndRule, isFirstLine, linePos == anchorPosition);

        if (ruleScanner == null)
            return null;

        if (ruleScanner.Scanner.FindNextMatch(lineText, linePos, _capturePool, out var index, out var captures))
        {
            return new MatchResult(captures, ruleScanner.Rules[index]);
        }
        return null;
    }

    private MatchResult MatchRuleOrInjections(Grammar grammar, ReadOnlyMemory<char> lineText, bool isFirstLine,
        in int linePos, StateStack stack, in int anchorPosition)
    {
        // Look for normal grammar rule
        var matchResult = MatchRule(grammar, lineText, isFirstLine, linePos, stack, anchorPosition);

        // Look for injected rules
        List<Injection> injections = grammar.GetInjections();

        if (injections.Count == 0)
        {
            // No injections whatsoever => early return
            return matchResult!;
        }

        var injectionResult = MatchInjections(injections, grammar, lineText, isFirstLine, linePos, stack, anchorPosition);

        if (injectionResult == null)
        {
            // No injections matched => early return
            return matchResult!;
        }

        if (matchResult == null)
        {
            // Only injections matched => early return
            return injectionResult;
        }

        // Decide if `matchResult` or `injectionResult` should win
        var matchResultScore = matchResult.CaptureIndexes[0].Start;
        var injectionResultScore = injectionResult.CaptureIndexes[0].Start;

        if (injectionResultScore < matchResultScore || (injectionResult.IsPriorityMatch && injectionResultScore == matchResultScore))
        {
            // injection won!
            return injectionResult;
        }

        return matchResult;
    }

    private MatchInjectionsResult? MatchInjections(List<Injection> injections, Grammar grammar,
                                                  ReadOnlyMemory<char> lineText, bool isFirstLine,
                                                  in int linePos, StateStack stack, in int anchorPosition)
    {
        // The lower the better
        var bestMatchRating = int.MaxValue;
        OnigCaptureIndex[]? bestMatchCaptureIndices = null;
        RuleId? bestMatchRuleId = null;
        var bestMatchResultPriority = 0;

        List<string> scopes = stack.ContentNameScopesList!.GetScopeNames();

        foreach (Injection injection in injections)
        {
            if (!injection.Match(scopes))
            {
                // injection selector doesn't match stack
                continue;
            }

            var ruleScanner = grammar.GetRule(injection.RuleId)!.Compile(grammar, null, isFirstLine, linePos == anchorPosition);
            if (!ruleScanner.Scanner.FindNextMatch(lineText, linePos, _capturePool, out var matchIndex, out var matchCaptures))
            {
                continue;
            }

            var matchRating = matchCaptures[0].Start;

            if (matchRating > bestMatchRating)
            {
                // Injections are sorted by priority, so the previous injection had a better or
                // equal priority
                continue;
            }

            bestMatchRating = matchRating;
            bestMatchCaptureIndices = matchCaptures;
            bestMatchRuleId = ruleScanner.Rules[matchIndex];
            bestMatchResultPriority = injection.Priority;

            if (bestMatchRating == linePos)
            {
                // No more need to look at the rest of the injections
                break;
            }
        }

        if (bestMatchCaptureIndices != null)
        {
            var matchedRuleId = bestMatchRuleId!;
            var matchCaptureIndices = bestMatchCaptureIndices;
            var isPriorityMatch = bestMatchResultPriority == -1;

            return new MatchInjectionsResult(
                matchCaptureIndices,
                matchedRuleId,
                isPriorityMatch);
        }

        return null;
    }

    private void HandleCaptures(Grammar grammar, ReadOnlyMemory<char> lineText, bool isFirstLine, StateStack stack,
        LineTokens lineTokens, List<CaptureRule> captures, OnigCaptureIndex[] captureIndices)
    {
        if (captures.Count == 0)
        {
            return;
        }

        var len = Math.Min(captures.Count, captureIndices.Length);
        _localStackBuffer.Clear();
        var localStack = _localStackBuffer;
        var maxEnd = captureIndices[0].End;
        OnigCaptureIndex captureIndex;

        for (var i = 0; i < len; i++)
        {
            var captureRule = captures[i];
            if (captureRule == null)
            {
                // Not interested
                continue;
            }

            captureIndex = captureIndices[i];

            if (captureIndex.Length == 0)
            {
                // Nothing really captured
                continue;
            }

            if (captureIndex.Start > maxEnd)
            {
                // Capture going beyond consumed string
                break;
            }

            // pop captures while needed
            while (localStack.Count > 0 && localStack[localStack.Count - 1].EndPos <= captureIndex.Start)
            {
                // pop!
                lineTokens.ProduceFromScopes(localStack[localStack.Count - 1].Scopes,
                    localStack[localStack.Count - 1].EndPos);
                localStack.RemoveAt(localStack.Count - 1);
            }

            if (localStack.Count > 0)
            {
                lineTokens.ProduceFromScopes(localStack[localStack.Count - 1].Scopes,
                    captureIndex.Start);
            }
            else
            {
                lineTokens.ProduceFromScopes(stack.ContentNameScopesList, captureIndex.Start);
            }

            if (captureRule.RetokenizeCapturedWithRuleId != null)
            {
                // the capture requires additional matching
                var scopeName = captureRule.GetName(lineText, captureIndices);
                AttributedScopeStack nameScopesList = stack.ContentNameScopesList!.PushAttributed(scopeName, grammar)!;
                var contentName = captureRule.GetContentName(lineText, captureIndices);
                var contentNameScopesList = nameScopesList.PushAttributed(contentName, grammar);

                // the capture requires additional matching
                StateStack stackClone = stack.Push(
                    captureRule.RetokenizeCapturedWithRuleId,
                    captureIndex.Start,
                    -1,
                    false,
                    null,
                    nameScopesList,
                    contentNameScopesList);

                TokenizeString(grammar,
                    lineText.SliceAtIndexes(0, captureIndex.End),
                    isFirstLine && captureIndex.Start == 0, captureIndex.Start, stackClone, lineTokens, false, TimeSpan.MaxValue);
                continue;
            }

            // push
            var captureRuleScopeName = captureRule.GetName(lineText, captureIndices);
            if (captureRuleScopeName != null)
            {
                // push
                var baseElement = localStack.Count == 0
                    ? stack.ContentNameScopesList
                    : localStack[^1].Scopes;

                var captureRuleScopesList = baseElement!.PushAttributed(captureRuleScopeName, grammar);
                localStack.Add(new LocalStackElement(captureRuleScopesList!, captureIndex.End));
            }
        }

        while (localStack.Count > 0)
        {
            // pop!
            lineTokens.ProduceFromScopes(localStack[localStack.Count - 1].Scopes,
                localStack[localStack.Count - 1].EndPos);
            localStack.RemoveAt(localStack.Count - 1);
        }
    }

    /**
    * Walk the stack from bottom to top, and check each while condition in this
     * order. If any fails, cut off the entire stack above the failed while
     * condition. While conditions may also advance the linePosition.
     */
    private WhileCheckResult CheckWhileConditions(Grammar grammar, ReadOnlyMemory<char> lineText,
                                                  bool isFirstLine, int linePos,
                                                  StateStack stack, LineTokens lineTokens)
    {
        var anchorPosition = stack.BeginRuleCapturedEOL ? 0 : -1;
        _whileRulesBuffer.Clear();
        var whileRules = _whileRulesBuffer;

        for (StateStack node = stack; node != null; node = node.Pop()!)
        {
            Rule? nodeRule = node.GetRule(grammar);

            if (nodeRule is BeginWhileRule beginWhileRule)
            {
                whileRules.Add(new WhileStack(node, beginWhileRule));
            }
        }
        for (var i = whileRules.Count - 1; i >= 0; i--)
        {
            var whileRule = whileRules[i]!;
            var ruleScanner = whileRule.Rule.CompileWhile(whileRule.Stack.EndRule!, isFirstLine, anchorPosition == linePos);

            if (ruleScanner.Scanner.FindNextMatch(lineText, linePos, _capturePool, out var whileIndex, out var whileCaptures))
            {
                var matchedRuleId = ruleScanner.Rules[whileIndex];
                if (!RuleId.WHILE_RULE.Equals(matchedRuleId))
                {
                    // we shouldn't end up here
                    stack = whileRule.Stack.Pop()!;
                    break;
                }
                if (whileCaptures.Length > 0)
                {
                    lineTokens.ProduceFromScopes(whileRule.Stack.ContentNameScopesList, whileCaptures[0].Start);
                    HandleCaptures(grammar, lineText, isFirstLine, whileRule.Stack, lineTokens, whileRule.Rule.WhileCaptures, whileCaptures);
                    lineTokens.ProduceFromScopes(whileRule.Stack.ContentNameScopesList, whileCaptures[0].End);
                    anchorPosition = whileCaptures[0].End;

                    if (whileCaptures[0].End > linePos)
                    {
                        linePos = whileCaptures[0].End;
                        isFirstLine = false;
                    }
                }
            }
            else
            {
                stack = whileRule.Stack.Pop()!;
                break;
            }
        }

        return new WhileCheckResult(stack, linePos, anchorPosition, isFirstLine);
    }

    internal static TokenizeStringResult TokenizeString(Grammar grammar, ReadOnlyMemory<char> lineText, bool isFirstLine,
                                                        int linePos, StateStack stack, LineTokens lineTokens,
                                                        bool checkWhileConditions, TimeSpan timeLimit)
    {
        var tokenizer = grammar.EnterTokenizer();
        tokenizer.Start(grammar, lineText, isFirstLine, linePos, stack, lineTokens);

        try
        {
            return tokenizer.Scan(checkWhileConditions, timeLimit);
        }
        finally
        {
            tokenizer.Finish();
            grammar.ExitTokenizer();
        }
    }

    private sealed class WhileStack
    {
        internal StateStack Stack { get; private set; }
        internal BeginWhileRule Rule { get; private set; }

        internal WhileStack(StateStack stack, BeginWhileRule rule)
        {
            Stack = stack;
            Rule = rule;
        }
    }

    private readonly struct WhileCheckResult
    {
        internal StateStack Stack { get; }
        internal int LinePos { get; }
        internal int AnchorPosition { get; }
        internal bool IsFirstLine { get; }

        internal WhileCheckResult(StateStack stack, int linePos, int anchorPosition, bool isFirstLine)
        {
            Stack = stack;
            LinePos = linePos;
            AnchorPosition = anchorPosition;
            IsFirstLine = isFirstLine;
        }
    }
}
