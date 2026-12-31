using Ohirok.CustomBindings;
using Ohirok.RuntimeMiddleware;
using Reqnroll;
using Reqnroll.BindingSkeletons;
using Reqnroll.Configuration;
using Reqnroll.Formatters.PubSub;
using Reqnroll.Infrastructure;
using Reqnroll.Plugins;
using Reqnroll.Tracing;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(Ohirok.Secrets.SecretsRuntimePlugin))]

namespace Ohirok.Secrets;

public sealed class SecretsRuntimePlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters,
        UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        CustomBindingsBootstrap.Setup(runtimePluginEvents);

        // Reqnroll takes the broker from the global container right after this event.
        runtimePluginEvents.CustomizeGlobalDependencies += (_, args) =>
            args.ObjectContainer.RegisterChainLink<ICucumberMessageBroker, CucumberMessageBroker, MaskingMessageBroker>();
        runtimePluginEvents.CustomizeTestThreadDependencies += (_, args) =>
        {
            // Not a chain link: a link here would wrap the tracer of the global container, which writes to another listener.
            args.ObjectContainer.RegisterFactoryAs<ITestTracer>(container => new TestTracer(
                new MaskingTraceListener(container.Resolve<ITraceListener>()),
                new MaskingStepFormatter(container.Resolve<IStepFormatter>()),
                container.Resolve<IStepDefinitionSkeletonProvider>(),
                container.Resolve<ReqnrollConfiguration>(),
                container.Resolve<IColorOutputTheme>(),
                container.Resolve<IColorOutputHelper>()));
            args.ObjectContainer.RegisterChainLink<IReqnrollOutputHelper, ReqnrollOutputHelper, MaskingOutputHelper>(order: MaskingOutputHelper.Order);
            args.ObjectContainer.RegisterChainLink<ITestExecutionEngine, TestExecutionEngine, MaskingExecutionEngine>();
        };
    }
}
