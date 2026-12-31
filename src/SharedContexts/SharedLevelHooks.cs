using Reqnroll;
using Reqnroll.Bindings;
using Reqnroll.Bindings.Discovery;
using Reqnroll.Bindings.Reflection;
using Reqnroll.BoDi;

namespace Ohirok.SharedContexts;

internal sealed class GlobalContainer(IObjectContainer container)
{
    public IObjectContainer Container { get; } = container;
}

/// <summary>The hooks that open a feature and a rule. They come before all others, so every hook and step below can read the
/// shared contexts. Registered by hand: no scanning of this assembly.</summary>
internal sealed class SharedLevelHooks(ScenarioContext scenarioContext, FeatureContext featureContext)
{
    internal static void Register(IObjectContainer globalContainer)
    {
        globalContainer.RegisterInstanceAs(new GlobalContainer(globalContainer));
        var registry = globalContainer.Resolve<IBindingRegistry>();
        var factory = globalContainer.Resolve<IBindingFactory>();
        Add(nameof(OpenFeature), HookType.BeforeFeature);
        Add(nameof(OpenRule), HookType.BeforeScenario);

        void Add(string method, HookType type) => registry.RegisterHookBinding(factory.CreateHookBinding(
            new RuntimeBindingMethod(typeof(SharedLevelHooks).GetMethod(method)!), type, null, int.MinValue));
    }

    public static async Task OpenFeature(FeatureContext featureContext)
    {
        var container = featureContext.FeatureContainer;
        var feature = SharedLevels.Of(featureContext.FeatureInfo, container.Resolve<GlobalContainer>().Container);
        await feature.Level.OpenAsync();
        container.RegisterInstanceAs(feature.Level.Context);
    }

    public async Task OpenRule()
    {
        var container = scenarioContext.ScenarioContainer;
        if (scenarioContext.RuleInfo is not { } ruleInfo)
        {
            container.RegisterFactoryAs<RuleContext>(_ => throw new InvalidOperationException(
                $"The scenario \"{scenarioContext.ScenarioInfo.Title}\" is not in a rule, so it has no RuleContext."));
            return;
        }

        var rule = SharedLevels.Of(featureContext.FeatureInfo).RuleOf(ruleInfo);
        await rule.OpenAsync();
        container.RegisterInstanceAs(rule.Context);
    }
}
