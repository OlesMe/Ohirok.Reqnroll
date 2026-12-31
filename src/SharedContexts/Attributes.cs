using Ohirok.CustomBindings;

namespace Ohirok.SharedContexts;

/// <summary>Runs once for a rule, before the first of its scenarios; the others wait, on any test thread. Filters: the tags
/// of the rule and of its feature.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class BeforeRuleAttribute : CustomHookAttribute
{
    internal const string EventKey = "SharedContexts.BeforeRule";

    public BeforeRuleAttribute(params string[] filters) : base(filters) { Event = EventKey; }
}

/// <summary>Runs once for a rule that was opened, after all scenarios of its feature. Filters: the tags of the rule and of
/// its feature.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class AfterRuleAttribute : CustomHookAttribute
{
    internal const string EventKey = "SharedContexts.AfterRule";

    public AfterRuleAttribute(params string[] filters) : base(filters) { Event = EventKey; }
}

/// <summary>Runs once for a feature, before the first <c>[BeforeFeature]</c> hook, however many test threads run its
/// scenarios. Filters: the tags of the feature.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class BeforeFeatureOnceAttribute : CustomHookAttribute
{
    internal const string EventKey = "SharedContexts.BeforeFeatureOnce";

    public BeforeFeatureOnceAttribute(params string[] filters) : base(filters) { Event = EventKey; }
}

/// <summary>Runs once for a feature, after its last scenario and the <c>[AfterFeature]</c> hooks of every test thread.
/// Filters: the tags of the feature.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class AfterFeatureOnceAttribute : CustomHookAttribute
{
    internal const string EventKey = "SharedContexts.AfterFeatureOnce";

    public AfterFeatureOnceAttribute(params string[] filters) : base(filters) { Event = EventKey; }
}
