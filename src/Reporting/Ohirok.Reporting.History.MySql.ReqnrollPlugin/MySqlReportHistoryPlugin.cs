using Ohirok.Reporting.History.MySql.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(MySqlReportHistoryPlugin))]

namespace Ohirok.Reporting.History.MySql.ReqnrollPlugin;

public sealed class MySqlReportHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<MySqlHistoryConfig>(runtimePluginEvents,
            cfg => new MySqlHistoryStorage(cfg.ConnectionString, cfg.AutoCreateDb));
    }
}
