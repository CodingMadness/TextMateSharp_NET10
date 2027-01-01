using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using TextMateSharp.Extensions;
using TextMateSharp.Grammars;

namespace TextMateSharp.Internal.Matcher;

internal sealed partial class MatcherBuilder<T>
{
    internal List<PriorityBasedMatcher<T>> Results { get; }
    private readonly Tokenizer _tokenizer;
    private readonly IMatchesName<T> _matchesName;
    private ReadOnlyMemory<char>? _token;

    internal MatcherBuilder(ReadOnlyMemory<char>? expression, IMatchesName<T>? matchesName)
    {
        if (expression is null)
        {
            throw new ArgumentNullException(nameof(expression));
        }

        ArgumentNullException.ThrowIfNull(matchesName);

        Results = [];
        _tokenizer = new Tokenizer(expression);
        _matchesName = matchesName;

        _token = _tokenizer.Next();

        while (_token != null)
        {
            var priority = InjectionPriority.Default;

            if (_token.Value.Span is [var side, ':'])
            {
                switch (side)
                {
                    case 'R':
                        priority = InjectionPriority.R;
                        break;
                    case 'L':
                        priority = InjectionPriority.L;
                        break;
                }
                _token = _tokenizer.Next();
            }
            var matcher = ParseConjunction();
            if (matcher != null)
            {
                Results.Add(new PriorityBasedMatcher<T>(matcher, priority));
            }
            if (!TokenIs(","))
            {
                break;
            }
            _token = _tokenizer.Next();
        }
    }

    private Func<T, bool>? ParseInnerExpression()
    {
        var firstMatcher = ParseConjunction();
        if (firstMatcher == null)
        {
            return null;
        }

        // Fast path: single conjunction, no OR separators.
        if (!TokenIs("|") && !TokenIs(","))
        {
            return firstMatcher;
        }

        var matchers = new List<Func<T, bool>>(4)
        {
            firstMatcher
        };
        while (true)
        {
            if (TokenIs("|") || TokenIs(","))
            {
                do
                {
                    _token = _tokenizer.Next();
                } while (TokenIs("|") || TokenIs(",")); // ignore subsequent
                // commas
            }
            else
            {
                break;
            }

            var matcher = ParseConjunction();
            if (matcher == null)
            {
                break;
            }

            matchers.Add(matcher);
            if (!TokenIs("|") && !TokenIs(","))
            {
                break;
            }
        }

        if (matchers.Count == 1)
        {
            return matchers[0];
        }
        // some (or)
        return matcherInput =>
        {
            for (var i = 0; i < matchers.Count; i++)
            {
                if (matchers[i].Invoke(matcherInput))
                {
                    return true;
                }
            }
            return false;
        };
    }

    private Func<T, bool>? ParseConjunction()
    {
        var firstMatcher = ParseOperand();
        if (firstMatcher == null)
        {
            return null;
        }

        // Fast path: single operand, no AND chain.
        var secondMatcher = ParseOperand();
        if (secondMatcher == null)
        {
            return firstMatcher;
        }

        var matchers = new List<Func<T, bool>>(4)
        {
            firstMatcher,
            secondMatcher
        };

        var matcher = ParseOperand();
        while (matcher != null)
        {
            matchers.Add(matcher);
            matcher = ParseOperand();
        }
        // every (and)
        return matcherInput =>
        {
            for (var i = 0; i < matchers.Count; i++)
            {
                if (!matchers[i].Invoke(matcherInput))
                {
                    return false;
                }
            }
            return true;
        };
    }

    private Func<T, bool>? ParseOperand()
    {
        if (TokenIs("-"))
        {
            _token = _tokenizer.Next();
            var expressionToNegate = ParseOperand();
            return matcherInput =>
            {
                if (expressionToNegate == null)
                {
                    return false;
                }
                return !expressionToNegate.Invoke(matcherInput);
            };
        }
        if (TokenIs("("))
        {
            _token = _tokenizer.Next();
            var expressionInParents = ParseInnerExpression();
            if (TokenIs(")"))
            {
                _token = _tokenizer.Next();
            }
            return expressionInParents;
        }
        if (IsIdentifier(_token))
        {
            var identifiers = new List<ReadOnlyMemory<char>>();
            do
            {
                identifiers.Add(_token.Value);
                _token = _tokenizer.Next();
            } while (_token != null && IsIdentifier(_token));
            return matcherInput => _matchesName.Match(identifiers, matcherInput);
        }
        return null;
    }

    private bool TokenIs(string value) => _token is { } token && token.Span.SequenceEqual(value);

    private static bool IsIdentifier([NotNullWhen(true)] ReadOnlyMemory<char>? token)
    {
        if (string.IsNullOrEmpty(token))
            return false;

        /* Aprox. 2-3 times faster than:
         * static final Pattern IDENTIFIER_REGEXP = Pattern.compile("[\\w\\.:]+");
         * IDENTIFIER_REGEXP.Matcher(token).matches();
         *
         * Aprox. 10% faster than:
         * token.chars().allMatch(ch -> ... )
         */
        foreach (var ch in token.Value.Span)
        {
            if (ch == '.' || ch == ':' || ch == '_'
                || ch is >= 'a' and <= 'z'
                || ch is >= 'A' and <= 'Z'
                || ch is >= '0' and <= '9')
                continue;
            return false;
        }
        return true;
    }

    private partial class Tokenizer(ReadOnlyMemory<char>? input)
    {
        private static readonly Regex REGEXP = TokenMatcher();
        private readonly ReadOnlyMemory<char> _input = input ?? throw new ArgumentNullException(nameof(input));
        private int _position;

        public ReadOnlyMemory<char>? Next()
        {
            var matches = REGEXP.EnumerateMatches(_input.Span, _position);

            if (!matches.MoveNext())
            {
                _position = _input.Length;
                return null;
            }

            var match = matches.Current;
            _position = match.Index + match.Length;
            return _input.Slice(match.Index, match.Length);
        }

        [GeneratedRegex(@"([LR]:|[\w\.:][\w\.:\-]*|[\,\|\-\(\)])")]
        private static partial Regex TokenMatcher();
    }
}
