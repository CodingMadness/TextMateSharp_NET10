using System.Collections.Generic;
using TextMateSharp.Internal.Oniguruma;

namespace TextMateSharp.Internal.Rules;

public sealed class RegExpSourceList
{
    private sealed class RegExpSourceListAnchorCache
    {
        internal CompiledRule A0_G0;
        internal CompiledRule A0_G1;
        internal CompiledRule A1_G0;
        internal CompiledRule A1_G1;
    }

    private readonly List<RegExpSource> _items = new();
    private bool _hasAnchors;
    private CompiledRule _cached;
    private readonly RegExpSourceListAnchorCache _anchorCache = new();
    private readonly OnigPatternCache _patternCache;

    public RegExpSourceList()
    {
    }

    // A list whose scanners share the patterns parsed by the grammar's other lists.
    internal RegExpSourceList(IRuleRegistry grammar)
    {
        _patternCache = (grammar as Grammars.Grammar)?.PatternCache;
    }

    internal void Push(RegExpSource item)
    {
        _items.Add(item);
        _hasAnchors = _hasAnchors ? _hasAnchors : item.HasAnchor();
    }

    internal void UnShift(RegExpSource item)
    {
        _items.Insert(0, item);
        _hasAnchors = _hasAnchors ? _hasAnchors : item.HasAnchor();
    }

    internal int Length()
    {
        return _items.Count;
    }

    internal void SetSource(int index, string newSource)
    {
        var r = _items[index];
        if (!r.GetSource().Equals(newSource))
        {
            // bust the cache
            _cached = null;
            _anchorCache.A0_G0 = null;
            _anchorCache.A0_G1 = null;
            _anchorCache.A1_G0 = null;
            _anchorCache.A1_G1 = null;

            r.SetSource(newSource);
        }
    }

    internal CompiledRule Compile(bool allowA, bool allowG)
    {
        if (!_hasAnchors)
        {
            if (_cached == null)
            {
                var regexps = new List<string>(_items.Count);
                foreach (var regExpSource in _items)
                {
                    regexps.Add(regExpSource.GetSource());
                }

                _cached = new CompiledRule(CreateOnigScanner(regexps.ToArray()), GetRules());
            }

            return _cached;
        }

        if (_anchorCache.A0_G0 == null)
        {
            _anchorCache.A0_G0 = !allowA && !allowG
                ? ResolveAnchors(allowA, allowG)
                : null;
        }

        if (_anchorCache.A0_G1 == null)
        {
            _anchorCache.A0_G1 = !allowA && allowG
                ? ResolveAnchors(allowA, allowG)
                : null;
        }

        if (_anchorCache.A1_G0 == null)
        {
            _anchorCache.A1_G0 = allowA && !allowG
                ? ResolveAnchors(allowA, allowG)
                : null;
        }

        if (_anchorCache.A1_G1 == null)
        {
            _anchorCache.A1_G1 = allowA && allowG
                ? ResolveAnchors(allowA, allowG)
                : null;
        }

        if (allowA)
        {
            if (allowG)
                return _anchorCache.A1_G1;

            return _anchorCache.A1_G0;
        }

        if (allowG)
            return _anchorCache.A0_G1;

        return _anchorCache.A0_G0;
    }

    private CompiledRule ResolveAnchors(bool allowA, bool allowG)
    {
        var regexps = new List<string>(_items.Count);
        foreach (var regExpSource in _items)
        {
            regexps.Add(regExpSource.ResolveAnchors(allowA, allowG));
        }

        return new CompiledRule(CreateOnigScanner(regexps.ToArray()), GetRules());
    }

    private OnigScanner CreateOnigScanner(string[] regexps)
    {
        if (_patternCache == null)
        {
            return new OnigScanner(regexps);
        }

        // A source with back-references is resolved against the text that began its rule: it is not kept.
        var cacheable = new bool[regexps.Length];
        for (var i = 0; i < cacheable.Length; i++)
        {
            cacheable[i] = !_items[i].HasBackReferences();
        }

        return new OnigScanner(regexps, cacheable, _patternCache);
    }

    private IList<RuleId> GetRules()
    {
        var ruleIds = new List<RuleId>(_items.Count);
        foreach (var item in _items)
        {
            ruleIds.Add(item.GetRuleId());
        }

        return ruleIds.ToArray();
    }
}