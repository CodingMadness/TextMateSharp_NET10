using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TextMateSharp.Internal.Types;
using TextMateSharp.Internal.Utils;

namespace TextMateSharp.Internal.Rules;

public static class RuleFactory
{
    private static CaptureRule CreateCaptureRule(IRuleFactoryHelper helper, string? name, string? contentName,
        RuleId? retokenizeCapturedWithRuleId)
    {
        return (CaptureRule)helper.RegisterRule(id => new CaptureRule(id, name, contentName, retokenizeCapturedWithRuleId));
    }

    [return: NotNullIfNotNull(nameof(desc))]
    public static RuleId? GetCompiledRuleId(IRawRule? desc, IRuleFactoryHelper helper, IRawRepository repository)
    {
        if (desc == null)
            return null;

        if (desc.GetId() is { } compiledId)
            return compiledId;

        return helper.RegisterRule(id =>
        {
            desc.SetId(id);

            var match = desc.GetMatch();
            if (match != null)
            {
                return new MatchRule(id, desc.GetName(), match,
                    CompileCaptures(desc.GetCaptures(), helper, repository));
            }

            var begin = desc.GetBegin();
            if (begin == null)
            {
                var r = repository;
                var descRepository = desc.GetRepository();
                if (descRepository != null)
                {
                    r = repository.Merge(descRepository);
                }
                return new IncludeOnlyRule(id, desc.GetName(), desc.GetContentName(),
                    CompilePatterns(desc.GetPatterns(), helper, r));
            }

            var ruleWhile = desc.GetWhile();
            var captures = desc.GetCaptures();
            var beginCaptures = desc.GetBeginCaptures() ?? captures;
            var whileCaptures = desc.GetWhileCaptures() ?? captures;
            var endCaptures = desc.GetEndCaptures() ?? captures;
            var patterns = desc.GetPatterns();
            if (ruleWhile != null)
            {
                return new BeginWhileRule(
                    id, desc.GetName(), desc.GetContentName(), begin,
                    CompileCaptures(beginCaptures, helper, repository),
                    ruleWhile,
                    CompileCaptures(whileCaptures, helper, repository),
                    CompilePatterns(patterns, helper, repository));
            }

            return new BeginEndRule(id, desc.GetName(), desc.GetContentName(), begin,
                CompileCaptures(beginCaptures, helper, repository),
                desc.GetEnd() ?? throw new TMException("A rule has a begin but neither an end nor a while."),
                CompileCaptures(endCaptures, helper, repository),
                desc.IsApplyEndPatternLast(),
                CompilePatterns(patterns, helper, repository));
        }).Id;
    }

    private static List<CaptureRule?> CompileCaptures(IRawCaptures? captures, IRuleFactoryHelper helper,
        IRawRepository repository)
    {
        if (captures == null)
        {
            return [];
        }

        int numericCaptureId;
        var maximumCaptureId = 0;

        // Find the maximum capture id
        foreach (var captureId in captures)
        {
            numericCaptureId = ParseInt(captureId);
            if (numericCaptureId > maximumCaptureId)
            {
                maximumCaptureId = numericCaptureId;
            }
        }

        // Initialize result: an id that has no capture stays null
        var r = new List<CaptureRule?>(maximumCaptureId + 1);
        for (var i = 0; i <= maximumCaptureId; i++)
        {
            r.Add(null);
        }

        // Fill out result
        foreach (var captureId in captures)
        {
            numericCaptureId = ParseInt(captureId);
            RuleId? retokenizeCapturedWithRuleId = null;
            var rule = captures.GetCapture(captureId)!;
            if (rule.GetPatterns() != null)
            {
                retokenizeCapturedWithRuleId = GetCompiledRuleId(rule, helper, repository);
            }
            r[numericCaptureId] = CreateCaptureRule(
                helper, rule.GetName(), rule.GetContentName(),
                retokenizeCapturedWithRuleId);
        }

        return r;
    }

    private static int ParseInt(string str)
    {
        int.TryParse(str, out var result);
        return result;
    }

    private static CompilePatternsResult CompilePatterns(ICollection<IRawRule>? patterns, IRuleFactoryHelper helper,
        IRawRepository repository)
    {
        var patternCount = patterns != null ? patterns.Count : 0;
        var r = new List<RuleId>(patternCount);
        RuleId? patternId;
        IRawGrammar? externalGrammar;
        Rule? rule;
        bool skipRule;

        if (patterns != null)
        {
            foreach (var pattern in patterns)
            {
                patternId = null;
                var include = pattern.GetInclude();

                if (include != null)
                {
                    if (include[0] == '#')
                    {
                        // Local include found in `repository`
                        var localIncludedRule = repository.GetProp(include.Substring(1));
                        if (localIncludedRule != null)
                        {
                            patternId = GetCompiledRuleId(localIncludedRule, helper, repository);
                        }
                        // console.warn('CANNOT find rule for scopeName: ' +
                        // pattern.include + ', I am: ',
                        // repository['$base'].name);
                    }
                    else if (include.Equals("$base") || include.Equals("$self"))
                    {
                        // Special include also found in `repository`
                        patternId = GetCompiledRuleId(repository.GetProp(include), helper,
                            repository);
                    }
                    else
                    {
                        string externalGrammarName;
                        string? externalGrammarInclude = null;
                        var sharpIndex = include.IndexOf('#');
                        if (sharpIndex >= 0)
                        {
                            externalGrammarName = include.SubstringAtIndexes(0, sharpIndex);
                            externalGrammarInclude = include.Substring(sharpIndex + 1);
                        }
                        else
                        {
                            externalGrammarName = include;
                        }
                        // External include
                        externalGrammar = helper.GetExternalGrammar(externalGrammarName, repository);

                        if (externalGrammar != null)
                        {
                            // A grammar has its repository and self rule once the registry returns it
                            var externalRepository = externalGrammar.GetRepository()!;
                            if (externalGrammarInclude != null)
                            {
                                var externalIncludedRule = externalRepository
                                    .GetProp(externalGrammarInclude);
                                if (externalIncludedRule != null)
                                {
                                    patternId = GetCompiledRuleId(externalIncludedRule, helper,
                                        externalRepository);
                                }
                                // console.warn('CANNOT find rule for
                                // scopeName: ' + pattern.include + ', I am:
                                // ', repository['$base'].name);
                            }
                            else
                            {
                                patternId = GetCompiledRuleId(externalRepository.GetSelf()!,
                                    helper, externalRepository);
                            }
                        }
                        // console.warn('CANNOT find grammar for scopeName:
                        // ' + pattern.include + ', I am: ',
                        // repository['$base'].name);
                    }
                }
                else
                {
                    patternId = GetCompiledRuleId(pattern, helper, repository);
                }

                if (patternId != null)
                {
                    rule = helper.GetRule(patternId);

                    skipRule = false;

                    if (rule is IncludeOnlyRule ior)
                    {
                        if (ior.HasMissingPatterns && ior.Patterns.Count == 0)
                        {
                            skipRule = true;
                        }
                    }
                    else if (rule is BeginEndRule br)
                    {
                        if (br.HasMissingPatterns && br.Patterns.Count == 0)
                        {
                            skipRule = true;
                        }
                    }
                    else if (rule is BeginWhileRule bwRule)
                    {
                        if (bwRule.HasMissingPatterns && bwRule.Patterns.Count == 0)
                        {
                            skipRule = true;
                        }
                    }

                    if (skipRule)
                    {
                        // console.log('REMOVING RULE ENTIRELY DUE TO EMPTY
                        // PATTERNS THAT ARE MISSING');
                        continue;
                    }

                    r.Add(patternId);
                }
            }
        }

        return new CompilePatternsResult(r, patternCount != r.Count);
    }
}