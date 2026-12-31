using Ohirok.Reporting.History.MsSql.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(MsSqlReportHistoryPlugin))]

namespace Ohirok.Reporting.History.MsSql.ReqnrollPlugin;

public sealed class MsSqlReportHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<MsSqlHistoryConfig>(runtimePluginEvents,
            cfg => new MsSqlHistoryStorage(cfg.ConnectionString, cfg.AutoCreateDb));
    }
}
