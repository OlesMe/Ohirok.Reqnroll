using Ohirok.PersistentCleanup.MySql.ReqnrollPlugin;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: RuntimePlugin(typeof(MySqlPersistentCleanupPlugin))]

namespace Ohirok.PersistentCleanup.MySql.ReqnrollPlugin;

public sealed class MySqlPersistentCleanupPlugin : IRuntimePlugin
{
    public void Initialize(RuntimePluginEvents runtimePluginEvents, RuntimePluginParameters runtimePluginParameters, UnitTestProviderConfiguration unitTestProviderConfiguration)
    {
        PersistentCleanupBootstrap.Setup<MySqlCleanupConfig>(runtimePluginEvents,
            cfg => new MySqlCleanupStorage(cfg.ConnectionString, cfg.AutoCreateDb));
    }
}
