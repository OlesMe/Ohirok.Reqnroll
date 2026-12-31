using Ohirok.PersistentCleanup.CosmosDb.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(CosmosDbPersistentCleanupPlugin))]

namespace Ohirok.PersistentCleanup.CosmosDb.ReqnrollPlugin;

public sealed class CosmosDbPersistentCleanupPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        PersistentCleanupBootstrap.Setup<CosmosDbCleanupConfig>(runtimePluginEvents,
            cfg => new CosmosDbCleanupStorage(cfg.ConnectionString, cfg.DatabaseId, cfg.ContainerId));
    }
}
