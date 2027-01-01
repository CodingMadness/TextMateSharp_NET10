using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Parser;

public class Raw : Dictionary<string, object?>, IRawRepository, IRawRule, IRawGrammar, IRawCaptures
{
    private const string FIRST_LINE_MATCH = "firstLineMatch";
    private const string FILE_TYPES = "fileTypes";
    private const string SCOPE_NAME = "scopeName";
    private const string APPLY_END_PATTERN_LAST = "applyEndPatternLast";
    private const string REPOSITORY = "repository";
    private const string INJECTION_SELECTOR = "injectionSelector";
    private const string INJECTIONS = "injections";
    private const string PATTERNS = "patterns";
    private const string WHILE_CAPTURES = "whileCaptures";
    private const string END_CAPTURES = "endCaptures";
    private const string INCLUDE = "include";
    private const string WHILE = "while";
    private const string END = "end";
    private const string BEGIN = "begin";
    private const string CAPTURES = "captures";
    private const string MATCH = "match";
    private const string BEGIN_CAPTURES = "beginCaptures";
    private const string CONTENT_NAME = "contentName";
    private const string NAME = "Name";
    private const string ID = "id";
    private const string DOLLAR_SELF = "$self";
    private const string DOLLAR_BASE = "$base";
    private StringBuilder? fileTypes;

    public IRawRepository Merge(params IRawRepository[] sources)
    {
        Raw target = [];
        foreach (IRawRepository source in sources)
        {
            Raw sourceRaw = (Raw)source;
            foreach (string key in sourceRaw.Keys)
            {
                target[key] = sourceRaw[key];
            }
        }
        return target;
    }

    public IRawRule? GetProp(ReadOnlySpan<char> name)
    {
        return this.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var result) ? (IRawRule?)result : null;
    }

    [DisallowNull]
    public IRawRule? Base
    {
        get => TryGetObject<IRawRule>(DOLLAR_BASE);
        set => this[DOLLAR_BASE] = value;
    }

    [DisallowNull]
    public IRawRule? Self
    {
        get => TryGetObject<IRawRule>(DOLLAR_SELF);
        set => this[DOLLAR_SELF] = value;
    }

    [DisallowNull]
    public RuleId? Id
    {
        get => TryGetObject<RuleId>(ID);
        set => this[ID] = value;
    }

    public ReadOnlyMemory<char>? Name
    {
        get => TryGetObject<string>(NAME)?.AsMemory();
        set => this[NAME] = value?.ToString();
    }

    public ReadOnlyMemory<char>? ContentName => TryGetObject<string>(CONTENT_NAME)?.AsMemory();

    public ReadOnlyMemory<char>? Match => TryGetObject<string>(MATCH)?.AsMemory();

    public IRawCaptures? Captures
    {
        get
        {
            UpdateCaptures(CAPTURES);
            return TryGetObject<IRawCaptures>(CAPTURES);
        }
    }

    private void UpdateCaptures(string name)
    {
        object? captures = TryGetObject<object>(name);
        
        if (captures is IList capturesList)
        {
            Raw rawCaptures = [];
            int i = 0;
            
            foreach (object? capture in capturesList)
            {
                i++;
                rawCaptures[i.ToString()] = capture;
            }
            this[name] = rawCaptures;
        }
    }

    public ReadOnlyMemory<char>? Begin => TryGetObject<string>(BEGIN)?.AsMemory();

    public ReadOnlyMemory<char>? While => TryGetObject<string>(WHILE)?.AsMemory();

    public ReadOnlyMemory<char>? Include
    {
        get => TryGetObject<string>(INCLUDE)?.AsMemory();
        set => this[INCLUDE] = value?.ToString();
    }

    [DisallowNull]
    public IRawCaptures? BeginCaptures
    {
        get
        {
            UpdateCaptures(BEGIN_CAPTURES);
            return TryGetObject<IRawCaptures>(BEGIN_CAPTURES);
        }
        set => this[BEGIN_CAPTURES] = value;
    }

    public ReadOnlyMemory<char>? End => TryGetObject<string>(END)?.AsMemory();

    public IRawCaptures? EndCaptures
    {
        get
        {
            UpdateCaptures(END_CAPTURES);
            return TryGetObject<IRawCaptures>(END_CAPTURES);
        }
    }

    public IRawCaptures? WhileCaptures
    {
        get
        {
            UpdateCaptures(WHILE_CAPTURES);
            return TryGetObject<IRawCaptures>(WHILE_CAPTURES);
        }
    }

    [DisallowNull]
    public ICollection<IRawRule>? Patterns
    {
        get
        {
            var result = TryGetObject<ICollection>(PATTERNS);

            if (result == null)
                return null;

            return [.. result.Cast<IRawRule>()];
        }
        set => this[PATTERNS] = value;
    }

    public Dictionary<string, IRawRule>? Injections
    {
        get
        {
            var result = TryGetObject<Raw>(INJECTIONS);

            if (result == null)
                return null;

            return ConvertToDictionary<IRawRule>(result);
        }
    }

    public ReadOnlyMemory<char>? InjectionSelector => TryGetObject<string>(INJECTION_SELECTOR)?.AsMemory();

    [DisallowNull]
    public IRawRepository? Repository
    {
        get => TryGetObject<IRawRepository>(REPOSITORY);
        set => this[REPOSITORY] = value;
    }

    public bool ApplyEndPatternLast
    {
        get => TryGetObject<object>(APPLY_END_PATTERN_LAST) switch
        {
            bool flag => flag,
            int number => number == 1,
            _ => false
        };
        set => this[APPLY_END_PATTERN_LAST] = value;
    }

    public ReadOnlyMemory<char>? ScopeName => TryGetObject<string>(SCOPE_NAME)?.AsMemory();

    public Lazy<StringBuilder>? FileTypes
    {
        get
        {
            if (fileTypes is null)
            {
                var unparsedFileTypes = TryGetObject<ICollection>(FILE_TYPES);

                if (unparsedFileTypes is not null)
                {
                    int rows = unparsedFileTypes.Count;
                    int bufferLen = 5; //most filetypes are between 3('.'included) and 5 chars long

                    fileTypes = new(rows * bufferLen);
                 
                    foreach (object fileType in unparsedFileTypes)
                    {
                        var extension = fileType.ToString().AsSpan().Trim();

                        if (extension.StartsWith('.'))
                            extension = extension.Slice(1);

                        if (!extension.IsEmpty)
                            fileTypes.Append(extension).Append(Environment.NewLine);
                    }
                }
            }
            return new Lazy<StringBuilder>(fileTypes!);
        }
    }
    
    public ReadOnlyMemory<char>? FirstLineMatch => TryGetObject<string>(FIRST_LINE_MATCH)?.AsMemory();

    public IRawRule? GetCapture(ReadOnlyMemory<char> captureId)
    {
        return GetProp(captureId.Span);
    }

    public IRawGrammar Clone()
    {
        return (IRawGrammar)Clone(this);
    }

    [return: NotNullIfNotNull(nameof(value))]
    public static object? Clone(object? value)
    {
        switch (value)
        {
            case Raw rawToClone:
            {
                Raw raw = [];

                foreach (string key in rawToClone.Keys)
                {
                    raw[key] = Clone(rawToClone[key]);
                }
                return raw;
            }
            case IList list:
            {
                List<object?> result = new(list.Count);
                foreach (object? item in list)
                {
                    result.Add(Clone(item));
                }
                return result;
            }
            default:
                return value;
        }
    }

    IEnumerator<ReadOnlyMemory<char>> IEnumerable<ReadOnlyMemory<char>>.GetEnumerator()
    {
        foreach (string key in Keys)
            yield return key.AsMemory();
    }

    private static Dictionary<string, T> ConvertToDictionary<T>(Raw raw)
    {
        Dictionary<string, T> result = new(raw.Keys.Count);

        foreach (string key in raw.Keys)
            result.Add(key, (T)raw[key]!);

        return result;
    }

    private T? TryGetObject<T>(string key)
    {
        if (!TryGetValue(key, out var result))
        {
            return default;
        }

        return (T?)result;
    }
}
