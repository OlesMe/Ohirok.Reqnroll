using Ohirok.Reporting.History.Redis.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(RedisReportHistoryPlugin))]

namespace Ohirok.Reporting.History.Redis.ReqnrollPlugin;

public sealed class RedisReportHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<RedisHistoryConfig>(runtimePluginEvents,
            cfg => new RedisHistoryStorage(cfg.ConnectionString, cfg.KeyPrefix, cfg.Database));
    }
}
