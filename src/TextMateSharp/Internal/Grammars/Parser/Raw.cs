using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Grammars.Parser;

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
    private const string NAME = "name";
    private const string ID = "id";
    private const string DOLLAR_SELF = "$self";
    private const string DOLLAR_BASE = "$base";
    private StringBuilder? fileTypes;

    public IRawRepository Merge(params IRawRepository[] sources)
    {
        Raw target = new Raw();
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

    public IRawRule? GetProp(string name)
    {
        return TryGetObject<IRawRule>(name);
    }

    public IRawRule? GetBase()
    {
        return TryGetObject<IRawRule>(DOLLAR_BASE);
    }

    public void SetBase(IRawRule ruleBase)
    {
        this[DOLLAR_BASE] = ruleBase;
    }

    public IRawRule? GetSelf()
    {
        return TryGetObject<IRawRule>(DOLLAR_SELF);
    }

    public void SetSelf(IRawRule self)
    {
        this[DOLLAR_SELF] = self;
    }

    public RuleId? GetId()
    {
        return TryGetObject<RuleId>(ID);
    }

    public void SetId(RuleId id)
    {
        this[ID] = id;
    }

    public string? GetName()
    {
        return TryGetObject<string>(NAME);
    }

    public void SetName(string name)
    {
        this[NAME] = name;
    }

    public string? GetContentName()
    {
        return TryGetObject<string>(CONTENT_NAME);
    }

    public string? GetMatch()
    {
        return TryGetObject<string>(MATCH);
    }

    public IRawCaptures? GetCaptures()
    {
        UpdateCaptures(CAPTURES);
        return TryGetObject<IRawCaptures>(CAPTURES);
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

    public string? GetBegin()
    {
        return TryGetObject<string>(BEGIN);
    }

    public string? GetWhile()
    {
        return TryGetObject<string>(WHILE);
    }

    public string? GetInclude()
    {
        return TryGetObject<string>(INCLUDE);
    }

    public void SetInclude(string include)
    {
        this[INCLUDE] = include;
    }

    public IRawCaptures? GetBeginCaptures()
    {
        UpdateCaptures(BEGIN_CAPTURES);
        return TryGetObject<IRawCaptures>(BEGIN_CAPTURES);
    }

    public void SetBeginCaptures(IRawCaptures beginCaptures)
    {
        this[BEGIN_CAPTURES] = beginCaptures;
    }

    public string? GetEnd()
    {
        return TryGetObject<string>(END);
    }

    public IRawCaptures? GetEndCaptures()
    {
        UpdateCaptures(END_CAPTURES);
        return TryGetObject<IRawCaptures>(END_CAPTURES);
    }

    public IRawCaptures? GetWhileCaptures()
    {
        UpdateCaptures(WHILE_CAPTURES);
        return TryGetObject<IRawCaptures>(WHILE_CAPTURES);
    }

    public ICollection<IRawRule>? GetPatterns()
    {
        var result = TryGetObject<ICollection>(PATTERNS);

        if (result == null)
            return null;

        return [.. result.Cast<IRawRule>()];
    }

    public void SetPatterns(ICollection<IRawRule> patterns)
    {
        this[PATTERNS] = patterns;
    }

    public Dictionary<string, IRawRule>? GetInjections()
    {
        var result = TryGetObject<Raw>(INJECTIONS);

        if (result == null)
            return null;

        return ConvertToDictionary<IRawRule>(result);
    }

    public string? GetInjectionSelector()
    {
        return TryGetObject<string>(INJECTION_SELECTOR);
    }

    public IRawRepository? GetRepository()
    {
        return TryGetObject<IRawRepository>(REPOSITORY);
    }

    public void SetRepository(IRawRepository repository)
    {
        this[REPOSITORY] = repository;
    }

    public bool IsApplyEndPatternLast()
    {
        var applyEndPatternLast = TryGetObject<object>(APPLY_END_PATTERN_LAST);
        if (applyEndPatternLast == null)
        {
            return false;
        }
        if (applyEndPatternLast is bool applyEndPatternLastBool)
        {
            return applyEndPatternLastBool;
        }
        if (applyEndPatternLast is int applyEndPatternLastInt)
        {
            return applyEndPatternLastInt == 1;
        }
        return false;
    }

    public void SetApplyEndPatternLast(bool applyEndPatternLast)
    {
        this[APPLY_END_PATTERN_LAST] = applyEndPatternLast;
    }

    public string? GetScopeName()
    {
        return TryGetObject<string>(SCOPE_NAME);
    }

    public StringBuilder? GetFileTypes()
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
                    var fileTypeAsStr = fileType.ToString().AsSpan();
                    bool fTypeValid = !(fileTypeAsStr.IsWhiteSpace() || fileTypeAsStr.IsEmpty);

                    if (fTypeValid && fileTypeAsStr.StartsWith('.'))
                    {
                        fileTypeAsStr = fileTypeAsStr.Slice(1);
                        fileTypes.Append(fileTypeAsStr).Append(Environment.NewLine);
                        fileTypes.Append(unparsedFileTypes); 
                    }
                }
            }
        }
        return fileTypes;
    }
    
    public string? GetFirstLineMatch()
    {
        return TryGetObject<string>(FIRST_LINE_MATCH);
    }

    public IRawRule? GetCapture(string captureId)
    {
        return GetProp(captureId);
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
                Raw raw = new Raw();

                foreach (string key in rawToClone.Keys)
                {
                    raw[key] = Clone(rawToClone[key]);
                }
                return raw;
            }
            case IList list:
            {
                List<object?> result =
                [
                    with(list.Count), ..from object? t in list select Clone(t)
                ];
                return result;
            }
            default:
                return value;
        }
    }

    IEnumerator<string> IEnumerable<string>.GetEnumerator()
    {
        return Keys.GetEnumerator();
    }

    private static Dictionary<string, T> ConvertToDictionary<T>(Raw raw)
    {
        Dictionary<string, T> result = new Dictionary<string, T>(raw.Keys.Count);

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
