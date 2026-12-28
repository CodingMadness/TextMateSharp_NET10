using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TextMateSharp.Internal.Rules;
using TextMateSharp.Internal.Types;

namespace TextMateSharp.Internal.Grammars.parser;

public class Raw : Dictionary<string, object>, IRawRepository, IRawRule, IRawGrammar, IRawCaptures
{
    private const string V = "include";
    private static readonly string FIRST_LINE_MATCH = "firstLineMatch";
    private static readonly string FILE_TYPES = "fileTypes";
    private static readonly string SCOPE_NAME = "scopeName";
    private static readonly string APPLY_END_PATTERN_LAST = "applyEndPatternLast";
    private static readonly string REPOSITORY = "repository";
    private static readonly string INJECTION_SELECTOR = "injectionSelector";
    private static readonly string INJECTIONS = "injections";
    private static readonly string PATTERNS = "patterns";
    private static readonly string WHILE_CAPTURES = "whileCaptures";
    private static readonly string END_CAPTURES = "endCaptures";
    private static readonly string INCLUDE = V;
    private static readonly string WHILE = "while";
    private static readonly string END = "end";
    private static readonly string BEGIN = "begin";
    private static readonly string CAPTURES = "captures";
    private static readonly string MATCH = "match";
    private static readonly string BEGIN_CAPTURES = "beginCaptures";
    private static readonly string CONTENT_NAME = "contentName";
    private static readonly string NAME = "name";
    private static readonly string ID = "id";
    private static readonly string DOLLAR_SELF = "$self";
    private static readonly string DOLLAR_BASE = "$base";
    private StringBuilder? fileTypes;

    public IRawRepository Merge(params IRawRepository[] sources)
    {
        var target = new Raw();
        foreach (var source in sources)
        {
            var sourceRaw = (Raw)source;
            foreach (var key in sourceRaw.Keys)
            {
                target[key] = sourceRaw[key];
            }
        }
        return target;
    }

    public IRawRule GetProp(string name)
    {
        return TryGetObject<IRawRule>(name);
    }

    public IRawRule GetBase()
    {
        return TryGetObject<IRawRule>(DOLLAR_BASE);
    }

    public void SetBase(IRawRule ruleBase)
    {
        this[DOLLAR_BASE] = ruleBase;
    }

    public IRawRule GetSelf()
    {
        return TryGetObject<IRawRule>(DOLLAR_SELF);
    }

    public void SetSelf(IRawRule self)
    {
        this[DOLLAR_SELF] = self;
    }

    public RuleId GetId()
    {
        return TryGetObject<RuleId>(ID);
    }

    public void SetId(RuleId id)
    {
        this[ID] = id;
    }

    public string GetName()
    {
        return TryGetObject<string>(NAME);
    }

    public void SetName(string? name)
    {
        this[NAME] = name;
    }

    public string GetContentName()
    {
        return TryGetObject<string>(CONTENT_NAME);
    }

    public string GetMatch()
    {
        return TryGetObject<string>(MATCH);
    }

    public IRawCaptures GetCaptures()
    {
        UpdateCaptures(CAPTURES);
        return TryGetObject<IRawCaptures>(CAPTURES);
    }

    private void UpdateCaptures(string name)
    {
        var captures = TryGetObject<object>(name);
        if (captures is IList capturesList)
        {
            var rawCaptures = new Raw();
            var i = 0;
            foreach (var capture in capturesList)
            {
                i++;
                rawCaptures[i.ToString()] = capture;
            }
            this[name] = rawCaptures;
        }
    }

    public string GetBegin()
    {
        return TryGetObject<string>(BEGIN);
    }

    public string GetWhile()
    {
        return TryGetObject<string>(WHILE);
    }

    public string GetInclude()
    {
        return TryGetObject<string>(INCLUDE);
    }

    public void SetInclude(string include)
    {
        this[INCLUDE] = include;
    }

    public IRawCaptures GetBeginCaptures()
    {
        UpdateCaptures(BEGIN_CAPTURES);
        return TryGetObject<IRawCaptures>(BEGIN_CAPTURES);
    }

    public void SetBeginCaptures(IRawCaptures beginCaptures)
    {
        this[BEGIN_CAPTURES] = beginCaptures;
    }

    public string GetEnd()
    {
        return TryGetObject<string>(END);
    }

    public IRawCaptures GetEndCaptures()
    {
        UpdateCaptures(END_CAPTURES);
        return TryGetObject<IRawCaptures>(END_CAPTURES);
    }

    public IRawCaptures GetWhileCaptures()
    {
        UpdateCaptures(WHILE_CAPTURES);
        return TryGetObject<IRawCaptures>(WHILE_CAPTURES);
    }

    public ICollection<IRawRule> GetPatterns()
    {
        var result = TryGetObject<ICollection>(PATTERNS);

        if (result == null)
            return null;

        return result.Cast<IRawRule>().ToList();
    }

    public void SetPatterns(ICollection<IRawRule>? patterns)
    {
        if (patterns is null)
            return;

        this[PATTERNS] = patterns;
    }

    public Dictionary<string, IRawRule> GetInjections()
    {
        var result = TryGetObject<Raw>(INJECTIONS);

        if (result == null)
            return null;

        return ConvertToDictionary<IRawRule>(result);
    }

    public string GetInjectionSelector()
    {
        return (string)this[INJECTION_SELECTOR];
    }

    public IRawRepository GetRepository()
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

    public string GetScopeName()
    {
        return TryGetObject<string>(SCOPE_NAME);
    }

    public StringBuilder GetFileTypes()
    {
        if (fileTypes == null)
        {
            List<string> list;
            var unparsedFileTypes = TryGetObject<ICollection>(FILE_TYPES);
            if (unparsedFileTypes != null)
            {
                list = new List<string>(unparsedFileTypes.Count);
                foreach (var o in unparsedFileTypes)
                {
                    var str = o.ToString();
                    // #202
                    if (!string.IsNullOrEmpty(str) && str[0] == '.')
                    {
                        str = str.Substring(1);
                    }
                    list.Add(str);
                }
            }
            else
            {
                list = new List<string>();
            }

            fileTypes = list;
        }
        return fileTypes;
    }

    public string GetFirstLineMatch()
    {
        return TryGetObject<string>(FIRST_LINE_MATCH);
    }

    public IRawRule GetCapture(string captureId)
    {
        return GetProp(captureId);
    }

    public IRawGrammar Clone()
    {
        return (IRawGrammar)Clone(this);
    }

    public object Clone(object value)
    {
        if (value is Raw rawToClone)
        {
            var raw = new Raw();

            foreach (var key in rawToClone.Keys)
            {
                raw[key] = Clone(rawToClone[key]);
            }
            return raw;
        }

        if (value is IList list)
        {
            var result = new List<object>(list.Count);
            for (var i = 0; i < list.Count; i++)
            {
                result.Add(Clone(list[i]));
            }
            return result;
        }

        if (value is string)
        {
            return value;
        }

        if (value is int)
        {
            return value;
        }

        if (value is bool)
        {
            return value;
        }
        return value;
    }

    IEnumerator<string> IEnumerable<string>.GetEnumerator()
    {
        return Keys.GetEnumerator();
    }

    private static Dictionary<string, T> ConvertToDictionary<T>(Raw raw)
    {
        var result = new Dictionary<string, T>(raw.Keys.Count);

        foreach (var key in raw.Keys)
            result.Add(key, (T)raw[key]);

        return result;
    }

    private T? TryGetObject<T>(string key)
    {
        if (!TryGetValue(key, out var result))
        {
            return default;
        }

        return (T)result;
    }
}
