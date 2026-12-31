using Ohirok.Reporting.History.FileSystem.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(FileSystemHistoryPlugin))]

namespace Ohirok.Reporting.History.FileSystem.ReqnrollPlugin;

public sealed class FileSystemHistoryPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        ReportHistoryBootstrap.Setup<FileSystemHistoryConfig>(runtimePluginEvents,
            cfg => new FileSystemHistoryStorage(cfg.FilePath, cfg.AutoCreateDb));
    }
}
