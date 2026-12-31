using Ohirok.CustomBindings;
using Ohirok.PluginChains.Common;
using Reqnroll.Bindings;
using Reqnroll.Bindings.Reflection;
using Reqnroll.BoDi;
using Reqnroll.Plugins;

namespace Ohirok.PersistentCleanup
{
    public static class PersistentCleanupBootstrap
    {
        public static void Setup<TConfig>(
            RuntimePluginEvents runtimePluginEvents,
            Func<TConfig, ICleanupStorage> storageFactory = null)
            where TConfig : CleanupConfigBase, new()
        {
            PluginConfigProvider.Initialize(runtimePluginEvents);
            CustomBindingsBootstrap.Setup(runtimePluginEvents);

            // Note: this handler is deliberately synchronous. Everything that is asynchronous
            // (storage initialization, flushing buffered records) is done lazily by CleanupService
            // on first use, so the container is never left half-configured.
            runtimePluginEvents.CustomizeGlobalDependencies += (sender, args) =>
            {
                TConfig config;
                try { config = CleanupConfigHelper.GetConfig<TConfig>(); }
                catch { config = new TConfig(); }

                var scopeOverride = Environment.GetEnvironmentVariable(CleanupConfigBase.ScopeEnvironmentVariable);
                if (!string.IsNullOrWhiteSpace(scopeOverride))
                    config.Scope = scopeOverride;

                if (!config.Enabled || !CustomBindingsConfig.AllowCustomBindings) return;

                var bindingProvider = args.ObjectContainer.Resolve<ICustomBindingProvider>();
                ICleanupStorage storage = storageFactory?.Invoke(config);

                var manager = new CleanupService(bindingProvider, args.ObjectContainer, storage, config);
                args.ObjectContainer.RegisterInstanceAs<ICleanupService>(manager);

                // Only storages created by an adapter plugin exist at this point.
                // A custom storage is attached later (UseStorage), so it performs leftovers from its own
                // [BeforeTestRun] hook instead - see the CustomStorage README.
                if (storage != null && config.AutoPerformOnStart)
                    RegisterLeftoversHook(args.ObjectContainer);
            };
        }

        // A hook and not an event handler: Reqnroll waits for it, so no scenario starts before the leftovers are deleted.
        // It is the first [BeforeTestRun] hook: what the hooks of the project add is of this run and has to stay.
        private static void RegisterLeftoversHook(IObjectContainer globalContainer)
        {
            var hook = new RuntimeBindingMethod(typeof(LeftoversHook).GetMethod(nameof(LeftoversHook.PerformLeftovers)));
            globalContainer.Resolve<IBindingRegistry>().RegisterHookBinding(
                globalContainer.Resolve<IBindingFactory>().CreateHookBinding(hook, HookType.BeforeTestRun, null, int.MinValue));
        }
    }

    /// <summary>The hook <see cref="PersistentCleanupBootstrap"/> registers by hand (no [Binding] scanning needed).</summary>
    internal static class LeftoversHook
    {
        public static Task PerformLeftovers(ICleanupService cleanup) => cleanup.PerformAllAsync();
    }
}
