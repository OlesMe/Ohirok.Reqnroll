using Ohirok.Reporting.History.CustomStorage.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(CustomStorageHistoryPlugin))]

namespace Ohirok.Reporting.History.CustomStorage.ReqnrollPlugin;

public sealed class CustomStorageHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<ReportHistoryConfigBase>(runtimePluginEvents);
    }
}
