using Ohirok.Reporting.History.CosmosDb.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(CosmosDbReportHistoryPlugin))]

namespace Ohirok.Reporting.History.CosmosDb.ReqnrollPlugin;

public sealed class CosmosDbReportHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<CosmosDbHistoryConfig>(runtimePluginEvents,
            cfg => new CosmosDbHistoryStorage(cfg.ConnectionString, cfg.DatabaseId, cfg.ContainerId));
    }
}
