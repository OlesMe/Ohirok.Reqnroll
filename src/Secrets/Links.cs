using Io.Cucumber.Messages.Types;
using Reqnroll;
using Reqnroll.Bindings;
using Reqnroll.Bindings.Reflection;
using Reqnroll.Formatters;
using Reqnroll.Formatters.PubSub;
using Reqnroll.Infrastructure;
using Reqnroll.Tracing;

namespace Ohirok.Secrets;

/// <summary>Every formatter, Reqnroll's own and those of plugins, gets its messages from the broker.</summary>
internal sealed class MaskingMessageBroker(ICucumberMessageBroker inner) : ICucumberMessageBroker
{
    public bool IsEnabled => inner.IsEnabled;

    public void Initialize() => inner.Initialize();

    public void FormatterInitialized(ICucumberMessageFormatter formatterSink, bool enabled) => inner.FormatterInitialized(formatterSink, enabled);

    public Task PublishAsync(Envelope message) => inner.PublishAsync(MessageMask.Apply(message));
}

/// <summary>What Reqnroll's tracer writes to the output of the test runner: step texts and errors. Every runner has a listener
/// of its own, so the tracer gets this one around it.</summary>
internal sealed class MaskingTraceListener(ITraceListener inner) : ITraceListener
{
    public void WriteTestOutput(string message) => inner.WriteTestOutput(TestSecrets.MaskIn(message));

    public void WriteToolOutput(string message) => inner.WriteToolOutput(TestSecrets.MaskIn(message));
}

/// <summary>Reqnroll shortens long arguments of a step in its trace. Half a secret would not be recognized any more, so they
/// are masked before that.</summary>
internal sealed class MaskingStepFormatter(IStepFormatter inner) : IStepFormatter
{
    public string GetStepDescription(StepInstance stepInstance) => inner.GetStepDescription(stepInstance);

    public string GetMatchText(BindingMatch match, object[] arguments) => inner.GetMatchText(match, Masked(arguments));

    public string GetMatchText(IBindingMethod method, object[] arguments) => inner.GetMatchText(method, Masked(arguments));

    public string GetStepText(StepInstance stepInstance) => inner.GetStepText(stepInstance);

    private static object[] Masked(object[] arguments)
        => arguments is null ? null! : [.. arguments.Select(a => a is string text ? TestSecrets.MaskIn(text) : a)];
}

/// <summary>The output of the tests, before the reporters that listen to Reqnroll's events get it.</summary>
internal sealed class MaskingOutputHelper(IReqnrollOutputHelper inner) : IReqnrollOutputHelper
{
    // Outside the SDK's link, which writes a part of the output to the events itself.
    public const int Order = -1_000_000;

    public void WriteLine(string message) => inner.WriteLine(TestSecrets.MaskIn(message));

    public void WriteLine(string format, params object[] args) => WriteLine(string.Format(format, args));

    public void AddAttachment(string filePath) => inner.AddAttachment(filePath);
}

/// <summary>The last place an error of a step or a hook goes through before the test runner gets it. Retry, XFail and the hooks
/// have seen it as it was thrown.</summary>
internal sealed class MaskingExecutionEngine(ITestExecutionEngine inner) : ITestExecutionEngine
{
    public FeatureContext FeatureContext => inner.FeatureContext;
    public ScenarioContext ScenarioContext => inner.ScenarioContext;
    public ITestThreadContext TestThreadContext => inner.TestThreadContext;

    public Task OnTestRunStartAsync() => MaskAsync(inner.OnTestRunStartAsync());
    public Task OnTestRunEndAsync() => MaskAsync(inner.OnTestRunEndAsync());
    public Task OnFeatureStartAsync(FeatureInfo featureInfo) => MaskAsync(inner.OnFeatureStartAsync(featureInfo));
    public Task OnFeatureEndAsync() => MaskAsync(inner.OnFeatureEndAsync());
    public void OnScenarioInitialize(ScenarioInfo scenarioInfo, RuleInfo ruleInfo) => inner.OnScenarioInitialize(scenarioInfo, ruleInfo);
    public Task OnScenarioStartAsync() => MaskAsync(inner.OnScenarioStartAsync());
    public Task OnAfterLastStepAsync() => MaskAsync(inner.OnAfterLastStepAsync());
    public Task OnScenarioEndAsync() => MaskAsync(inner.OnScenarioEndAsync());
    public Task OnScenarioSkippedAsync() => MaskAsync(inner.OnScenarioSkippedAsync());

    public Task StepAsync(StepDefinitionKeyword stepDefinitionKeyword, string keyword, string text, string multilineTextArg, Table tableArg)
        => MaskAsync(inner.StepAsync(stepDefinitionKeyword, keyword, text, multilineTextArg, tableArg));

    public void Pending() => inner.Pending();

    private static async Task MaskAsync(Task call)
    {
        try
        {
            await call;
        }
        catch (System.Exception exception)
        {
            ExceptionMask.Apply(exception);
            throw;
        }
    }
}
