using Ohirok.Reporting.History.PostgreSql.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(PostgreSqlReportHistoryPlugin))]

namespace Ohirok.Reporting.History.PostgreSql.ReqnrollPlugin;

public sealed class PostgreSqlReportHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<PostgreSqlHistoryConfig>(runtimePluginEvents,
            cfg => new PostgreSqlHistoryStorage(cfg.ConnectionString, cfg.AutoCreateDb));
    }
}
