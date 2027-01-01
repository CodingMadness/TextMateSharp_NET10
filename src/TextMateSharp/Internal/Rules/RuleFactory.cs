using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TextMateSharp.Internal.Types;
using System;

namespace TextMateSharp.Internal.Rules;

public static class RuleFactory
{
    private static CaptureRule CreateCaptureRule(IRuleFactoryHelper helper, ReadOnlyMemory<char> name, ReadOnlyMemory<char> contentName,
        RuleId? retokenizeCapturedWithRuleId)
    {
        return (CaptureRule)helper.RegisterRule(id => new CaptureRule(id, name, contentName, retokenizeCapturedWithRuleId));
    }

    [return: NotNullIfNotNull(nameof(desc))]
    public static RuleId? GetCompiledRuleId(IRawRule? desc, IRuleFactoryHelper helper, IRawRepository repository)
    {
        if (desc == null)
            return null;

        if (desc.Id is { } compiledId)
            return compiledId;

        return helper.RegisterRule(id =>
        {
            desc.Id = id;

            var name = desc.Name.AsMemory();
            var contentName = desc.ContentName.AsMemory();

            if (desc.Match is { } match)
            {
                return new MatchRule(id, name, match.AsMemory(),
                    CompileCaptures(desc.Captures, helper, repository));
            }

            if (desc.Begin is not { } begin)
            {
                var r = repository;
                var descRepository = desc.Repository;
                if (descRepository != null)
                {
                    r = repository.Merge(descRepository);
                }
                return new IncludeOnlyRule(id, name, contentName,
                    CompilePatterns(desc.Patterns, helper, r));
            }

            var captures = desc.Captures;
            var beginCaptures = desc.BeginCaptures ?? captures;
            var whileCaptures = desc.WhileCaptures ?? captures;
            var endCaptures = desc.EndCaptures ?? captures;
            var patterns = desc.Patterns;
            
            if (desc.While is { } ruleWhile)
            {
                return new BeginWhileRule(
                    id, name, contentName, begin.AsMemory(),
                    CompileCaptures(beginCaptures, helper, repository),
                    ruleWhile.AsMemory(),
                    CompileCaptures(whileCaptures, helper, repository),
                    CompilePatterns(patterns, helper, repository));
            }

            return new BeginEndRule(id, name, contentName, begin.AsMemory(),
                CompileCaptures(beginCaptures, helper, repository),
                desc.End?.AsMemory() ?? throw new TMException("A rule has a begin but neither an end nor a while."),
                CompileCaptures(endCaptures, helper, repository),
                desc.ApplyEndPatternLast,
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
            // Captures can hold something other than a rule, such as the "comment" text in the YAML grammars
            if (captures.GetCapture(captureId) is not { } rule)
                continue;

            numericCaptureId = ParseInt(captureId);
            RuleId? retokenizeCapturedWithRuleId = null;
            if (rule.Patterns != null)
            {
                retokenizeCapturedWithRuleId = GetCompiledRuleId(rule, helper, repository);
            }
            r[numericCaptureId] = CreateCaptureRule(
                helper, rule.Name.AsMemory(), rule.ContentName.AsMemory(),
                retokenizeCapturedWithRuleId);
        }

        return r;
    }

    private static int ParseInt(ReadOnlyMemory<char> str)
    {
        int.TryParse(str.Span, out var result);
        return result;
    }

    private static CompilePatternsResult CompilePatterns(IList<IRawRule>? patterns, IRuleFactoryHelper helper, IRawRepository repository)
    {
        var patternCount = patterns?.Count ?? 0;
        var ruleIds = new List<RuleId>(patternCount);

        if (patterns != null)
        {
            foreach (var pattern in patterns)
            {
                RuleId patternId = RuleId.NO_RULE;
                
                if (pattern.Include is { } includeText)
                {
                    var include = includeText.AsMemory();

                    if (include.Span[0] == '#')
                    {
                        // Local include found in `repository`
                        var localIncludedRule = repository.GetProp(include.Span[1..]);
                        
                        if (localIncludedRule != null)
                        {
                            patternId = (RuleId)GetCompiledRuleId(localIncludedRule, helper, repository);
                        }
                        // console.warn('CANNOT find rule for scopeName: ' +
                        // pattern.include + ', I am: ',
                        // repository['$base'].Name);
                    }
                    else if (include.Span is "$base" or "$self")
                    {
                        // Special include also found in `repository`
                        patternId = GetCompiledRuleId(repository.GetProp(include.Span), helper, repository) ?? RuleId.NO_RULE;
                    }
                    else
                    {
                        ReadOnlyMemory<char> externalGrammarName;
                        ReadOnlySpan<char> externalGrammarInclude = [];
                        
                        var sharpIndex = include.Span.IndexOf('#');
                        
                        if (sharpIndex >= 0)
                        {
                            externalGrammarName = include[..sharpIndex];
                            externalGrammarInclude = include.Span[(sharpIndex + 1)..];
                        }
                        else
                        {
                            externalGrammarName = include;
                        }
                        // External include
                        var externalGrammar = helper.GetExternalGrammar(externalGrammarName, repository);

                        if (externalGrammar != null)
                        {
                            // A grammarBase has its repository and self rule once the registry returns it
                            var externalRepository = externalGrammar.Repository!;
                            
                            if (!externalGrammarInclude.IsEmpty)
                            {
                                var externalIncludedRule = externalRepository.GetProp(externalGrammarInclude);
                                
                                if (externalIncludedRule != null)
                                {
                                    patternId = (RuleId)GetCompiledRuleId(externalIncludedRule, helper, externalRepository);
                                }
                                // console.warn('CANNOT find rule for
                                // scopeName: ' + pattern.include + ', I am:
                                // ', repository['$base'].Name);
                            }
                            else
                            {
                                patternId = (RuleId)GetCompiledRuleId(externalRepository.Self!, helper, externalRepository);
                            }
                        }
                        // console.warn('CANNOT find grammarBase for scopeName:
                        // ' + pattern.include + ', I am: ',
                        // repository['$base'].Name);
                    }
                }
                else
                {
                    patternId = (RuleId)GetCompiledRuleId(pattern, helper, repository);
                }

                if (patternId != RuleId.NO_RULE)
                {
                    var rule = helper.GetRule(patternId);

                    var skipRule = false;

                    switch (rule)
                    {
                        case IncludeOnlyRule ior:
                        {
                            if (ior is { HasMissingPatterns: true, Patterns.Count: 0 })
                            {
                                skipRule = true;
                            }

                            break;
                        }
                        case BeginEndRule br:
                        {
                            if (br is { HasMissingPatterns: true, Patterns.Count: 0 })
                            {
                                skipRule = true;
                            }

                            break;
                        }
                        case BeginWhileRule bwRule:
                        {
                            if (bwRule is { HasMissingPatterns: true, Patterns.Count: 0 })
                            {
                                skipRule = true;
                            }

                            break;
                        }
                    }

                    if (skipRule)
                    {
                        // console.log('REMOVING RULE ENTIRELY DUE TO EMPTY
                        // PATTERNS THAT ARE MISSING');
                        continue;
                    }

                    ruleIds.Add(patternId);
                }
            }
        }

        return new CompilePatternsResult(ruleIds, patternCount != ruleIds.Count);
    }
}