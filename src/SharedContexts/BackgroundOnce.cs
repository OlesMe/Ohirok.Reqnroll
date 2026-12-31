using System.Runtime.CompilerServices;
using Ohirok.PluginChains.Common;
using Reqnroll;
using Reqnroll.Bindings;
using Reqnroll.Infrastructure;
using Reqnroll.Tracing;

namespace Ohirok.SharedContexts;

/// <summary>Called by the generated code before each step of a <c>#once</c> Background.</summary>
public static class BackgroundOnce
{
    internal sealed class Step(bool ofRule, int index)
    {
        public bool OfRule { get; } = ofRule;
        public int Index { get; } = index;
    }

    private sealed class Mark
    {
        public Step? Pending;
    }

    private static readonly ConditionalWeakTable<ScenarioContext, Mark> Marks = new();

    internal static readonly CallLocal<Step> Current = new();

    /// <summary>The next step is the <paramref name="index"/>th of the Background of the feature or of the rule.</summary>
    public static void Next(ITestRunner testRunner, bool ofRule, int index)
        => Marks.GetOrCreateValue(testRunner.ScenarioContext).Pending = new Step(ofRule, index);

    internal static Step? Take(ScenarioContext scenarioContext)
    {
        if (!Marks.TryGetValue(scenarioContext, out var mark)) return null;
        var step = mark.Pending;
        mark.Pending = null;
        return step;
    }
}

/// <summary>The outermost link: ties the mark of the generated code to the call of the step before anything waits.</summary>
internal sealed class OnceMarkInvoker(IAsyncBindingInvoker inner) : IAsyncBindingInvoker
{
    public const int Order = -4000;

    public async Task<object> InvokeBindingAsync(IBinding binding, IContextManager contextManager, object[] arguments,
        ITestTracer testTracer, DurationHolder durationHolder)
    {
        // Only a step has a mark. Set for every step: one called from another step must not see the mark of that one.
        if (binding is IStepDefinitionBinding && contextManager.ScenarioContext is { } scenario)
            BackgroundOnce.Current.Value = BackgroundOnce.Take(scenario);
        return await inner.InvokeBindingAsync(binding, contextManager, arguments, testTracer, durationHolder);
    }
}

/// <summary>The innermost link: calls the step method in the first scenario and waits for its result in the others. What
/// other plugins do around a step, they do in every scenario.</summary>
internal sealed class OnceInvoker(IAsyncBindingInvoker inner) : IAsyncBindingInvoker
{
    public const int Order = 5000;

    public async Task<object> InvokeBindingAsync(IBinding binding, IContextManager contextManager, object[] arguments,
        ITestTracer testTracer, DurationHolder durationHolder)
    {
        if (binding is not IStepDefinitionBinding || BackgroundOnce.Current.Value is not { } step)
            return await inner.InvokeBindingAsync(binding, contextManager, arguments, testTracer, durationHolder);

        var scenario = contextManager.ScenarioContext;
        var feature = SharedLevels.Of(contextManager.FeatureContext.FeatureInfo);
        var rule = step.OfRule ? feature.RuleOf(scenario.RuleInfo) : null;
        var run = rule?.Background ?? feature.Level.Background;

        if (!run.IsRunBy(scenario, scenario.ScenarioInfo.Title,
                () => scenario.ScenarioContainer.RegisterInstanceAs(new EndOfScenario(run), dispose: true)))
        {
            await run.WaitAsync(step.Index);
            scenario.ScenarioContainer.Resolve<IReqnrollOutputHelper>()
                .WriteLine($"[ONCE] done for the {(step.OfRule ? "rule" : "feature")} in the scenario \"{run.Scenario}\"");
            return null!;
        }

        ((SharedContext?)rule?.Context ?? feature.Level.Context).LetWrite();
        try
        {
            var result = await inner.InvokeBindingAsync(binding, contextManager, arguments, testTracer, durationHolder);
            run.Passed(step.Index);
            return result;
        }
        catch (Exception ex)
        {
            run.Failed(step.Index, ex);
            throw;
        }
    }

    // Disposed with the scenario's container, after its last hook.
    private sealed class EndOfScenario(OnceRun run) : IDisposable
    {
        public void Dispose() => run.End();
    }
}
