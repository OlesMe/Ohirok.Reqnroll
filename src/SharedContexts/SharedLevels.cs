using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Reqnroll;
using Reqnroll.BoDi;

namespace Ohirok.SharedContexts;

/// <summary>The features that are open now. Reqnroll keeps a feature context for each test thread; what the threads have in
/// common is the feature's static <see cref="FeatureInfo"/> and the teardown of its test class.</summary>
public static class SharedLevels
{
    private static readonly ConcurrentDictionary<object, FeatureLevel> Features = new(ReferenceComparer.Instance);

    internal static FeatureLevel Of(FeatureInfo featureInfo, IObjectContainer globalContainer)
        => Features.GetOrAdd(featureInfo, key => new FeatureLevel((FeatureInfo)key, globalContainer));

    internal static FeatureLevel Of(FeatureInfo featureInfo) => Features[featureInfo];

    /// <summary>Called by the generated teardown of a test class, around the code Reqnroll generates there: closes the rules,
    /// lets every test thread finish the feature, then closes the feature.</summary>
    public static async Task EndFeatureAsync(FeatureInfo featureInfo, Func<Task> finishOnThreads)
    {
        Features.TryRemove(featureInfo, out var feature);

        var errors = new List<Exception>();
        if (feature != null) errors.AddRange(await feature.CloseRulesAsync().ConfigureAwait(false));
        try
        {
            await finishOnThreads().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            errors.Add(ex);
        }
        if (feature != null) errors.AddRange(await feature.Level.CloseAsync().ConfigureAwait(false));

        if (errors.Count == 1) ExceptionDispatchInfo.Capture(errors[0]).Throw();
        if (errors.Count > 1) throw new AggregateException($"Closing the feature \"{featureInfo.Title}\" failed.", errors);
    }
}

internal sealed class FeatureLevel(FeatureInfo featureInfo, IObjectContainer globalContainer)
{
    private readonly List<SharedLevel<RuleContext>> _rules = [];

    public SharedLevel<SharedFeatureContext> Level { get; } = new(new SharedFeatureContext(featureInfo), globalContainer,
        BeforeFeatureOnceAttribute.EventKey, AfterFeatureOnceAttribute.EventKey, featureInfo.Tags);

    /// <summary>The rule of a scenario. Each test makes a <see cref="RuleInfo"/> of its own, so a rule is known by its
    /// title.</summary>
    public SharedLevel<RuleContext> RuleOf(RuleInfo ruleInfo)
    {
        lock (_rules)
        {
            var rule = _rules.Find(r => r.Context.RuleInfo.Title == ruleInfo.Title);
            if (rule == null)
            {
                rule = new SharedLevel<RuleContext>(new RuleContext(ruleInfo, Level.Context), Level.Container,
                    BeforeRuleAttribute.EventKey, AfterRuleAttribute.EventKey, featureInfo.Tags.Concat(ruleInfo.Tags ?? []));
                _rules.Add(rule);
            }
            return rule;
        }
    }

    public async Task<List<Exception>> CloseRulesAsync()
    {
        var errors = new List<Exception>();
        foreach (var rule in Enumerable.Reverse(_rules))
            errors.AddRange(await rule.CloseAsync().ConfigureAwait(false));
        return errors;
    }
}
