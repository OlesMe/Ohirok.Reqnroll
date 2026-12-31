using Ohirok.PluginChains.Common;
using Reqnroll.Plugins;

namespace Ohirok.Reporting.History
{
    public static class ReportHistoryBootstrap
    {
        public static void Setup<TConfig>(
            RuntimePluginEvents runtimePluginEvents,
            Func<TConfig, IReportHistoryStorage>? storageFactory = null)
            where TConfig : ReportHistoryConfigBase, new()
        {
            PluginConfigProvider.Initialize(runtimePluginEvents);

            // Not async: Reqnroll does not wait for this handler, and the formatter takes the storage right after it.
            runtimePluginEvents.CustomizeGlobalDependencies += (_, args) =>
            {
                TConfig config;
                try { config = ReportHistoryConfigHelper.GetConfig<TConfig>(); }
                catch { config = new TConfig(); }

                if (!config.Enabled) return;

                var storage = storageFactory == null ? null : new DeferredHistoryStorage(() => storageFactory(config));
                args.ObjectContainer.RegisterInstanceAs<IReportHistoryStorage>(new ReportHistoryStorageProxy(storage));
            };
        }
    }
}
