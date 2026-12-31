using Ohirok.Reporting.History.MongoDb.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(MongoDbReportHistoryPlugin))]

namespace Ohirok.Reporting.History.MongoDb.ReqnrollPlugin;

public sealed class MongoDbReportHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<MongoDbHistoryConfig>(runtimePluginEvents,
            cfg => new MongoDbHistoryStorage(cfg.ConnectionString, cfg.DatabaseName, cfg.CollectionName));
    }
}
