using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace TextMateSharp.Internal.Matcher;

internal sealed partial class MatcherBuilder<T>
{
    internal List<PriorityBasedMatcher<T>> Results { get; }
    private readonly Tokenizer _tokenizer;
    private readonly IMatchesName<T> _matchesName;
    private string? _token;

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
            var priority = 0;

            if (_token.Length == 2 && _token[1] == ':')
            {
                switch (_token[0])
                {
                    case 'R':
                        priority = 1;
                        break;
                    case 'L':
                        priority = -1;
                        break;
                }
                _token = _tokenizer.Next();
            }
            var matcher = ParseConjunction();
            if (matcher != null)
            {
                Results.Add(new PriorityBasedMatcher<T>(matcher, priority));
            }
            if (!",".Equals(_token))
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
        if (!"|".Equals(_token) && !",".Equals(_token))
        {
            return firstMatcher;
        }

        var matchers = new List<Func<T, bool>>(4)
        {
            firstMatcher
        };
        while (true)
        {
            if ("|".Equals(_token) || ",".Equals(_token))
            {
                do
                {
                    _token = _tokenizer.Next();
                } while ("|".Equals(_token) || ",".Equals(_token)); // ignore subsequent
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
            if (!"|".Equals(_token) && !",".Equals(_token))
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
        if ("-".Equals(_token))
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
        if ("(".Equals(_token))
        {
            _token = _tokenizer.Next();
            var expressionInParents = ParseInnerExpression();
            if (")".Equals(_token))
            {
                _token = _tokenizer.Next();
            }
            return expressionInParents;
        }
        if (IsIdentifier(_token))
        {
            var identifiers = new List<string>();
            do
            {
                identifiers.Add(_token);
                _token = _tokenizer.Next();
            } while (_token != null && IsIdentifier(_token));
            return matcherInput => _matchesName.Match(identifiers, matcherInput);
        }
        return null;
    }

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
        for (var i = 0; i < token.Length; i++)
        {
            var ch = token[i];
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
        private Match? _currentMatch;

        public string? Next()
        {
            if (_currentMatch == null)
            {
                _currentMatch = REGEXP.Match(_input);
            }
            else
            {
                _currentMatch = _currentMatch.NextMatch();
            }

            if (_currentMatch.Success)
                return _currentMatch.Value;

            return null;
        }

        [GeneratedRegex(@"([LR]:|[\w\.:][\w\.:\-]*|[\,\|\-\(\)])")]
        private static partial Regex TokenMatcher();
    }
}
