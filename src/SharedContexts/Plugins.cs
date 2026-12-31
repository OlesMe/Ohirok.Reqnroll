using Ohirok.CustomBindings;
using Ohirok.GenerationInterceptor.Core;
using Ohirok.PluginChains.Common;
using Ohirok.RuntimeMiddleware;
using Reqnroll.Bindings;
using Reqnroll.Generator.Plugins;
using Reqnroll.Infrastructure;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(Ohirok.SharedContexts.SharedContextsRuntimePlugin))]
[assembly: GeneratorPlugin(typeof(Ohirok.SharedContexts.SharedContextsGeneratorPlugin))]

namespace Ohirok.SharedContexts;

public sealed class SharedContextsRuntimePlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters,
        UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        CustomBindingsBootstrap.Setup(runtimePluginEvents);

        runtimePluginEvents.CustomizeGlobalDependencies += (_, args) => SharedLevelHooks.Register(args.ObjectContainer);
        runtimePluginEvents.CustomizeTestThreadDependencies += (_, args) =>
        {
            args.ObjectContainer.RegisterChainLink<IAsyncBindingInvoker, BindingInvoker, OnceMarkInvoker>(order: OnceMarkInvoker.Order);
            args.ObjectContainer.RegisterChainLink<IAsyncBindingInvoker, BindingInvoker, OnceInvoker>(order: OnceInvoker.Order);
        };
    }
}

public sealed class SharedContextsGeneratorPlugin : IGeneratorPlugin
{
    public void Initialize(GeneratorPluginEvents generatorPluginEvents, GeneratorPluginParameters generatorPluginParameters,
        UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        PluginConfigProvider.Initialize(generatorPluginEvents);
        generatorPluginEvents.CustomizeDependencies += (_, args) =>
            InterceptorRegistry.Register(args.ObjectContainer, new SharedContextsInterceptor());
    }
}
