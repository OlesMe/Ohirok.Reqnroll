using NUnit.Framework;
using Ohirok.PluginChains.Common;
using Reqnroll.BoDi;
using Reqnroll.Configuration;
using Reqnroll.Plugins;

namespace Ohirok.Reporting.History.FileSystem.Tests;

/// <summary>The formatter takes the storage while Reqnroll builds its global container, which does not wait for a
/// connection to a database.</summary>
[TestFixture]
public class HistoryStorageRegistrationTests
{
    [SetUp, TearDown]
    public void Reset() => PluginConfigProvider.Reset();

    [Test]
    public async Task A_Storage_That_Connects_Slowly_Is_There_At_Once_And_Is_Initialized_Before_Its_First_Use()
    {
        var database = new SlowStorage();
        using var container = new ObjectContainer();
        var events = new RuntimePluginEvents();
        ReportHistoryBootstrap.Setup<ReportHistoryConfigBase>(events, _ => database);

        events.RaiseCustomizeGlobalDependencies(container, ConfigurationLoader.GetDefault());

        Assert.That(container.IsRegistered<IReportHistoryStorage>(), Is.True);
        var storage = container.Resolve<IReportHistoryStorage>();
        await Task.WhenAll(storage.SaveRunAsync(new ReportHistoryRunSnapshot()), storage.GetRecentRunsAsync(5));
        await storage.GetRecentRunsAsync(5);
        Assert.That(database.Calls[..2], Is.EqualTo(new[] { "initializing", "initialized" }));
        Assert.That(database.Calls[2..], Is.EquivalentTo(new[] { "save", "get", "get" }));
    }

    [Test]
    public void A_Storage_That_Cannot_Connect_Fails_Its_Caller_And_Not_The_Process()
    {
        using var container = new ObjectContainer();
        var events = new RuntimePluginEvents();
        ReportHistoryBootstrap.Setup<ReportHistoryConfigBase>(events, _ => new SlowStorage { Error = "no such host" });

        events.RaiseCustomizeGlobalDependencies(container, ConfigurationLoader.GetDefault());

        var storage = container.Resolve<IReportHistoryStorage>();
        Assert.That(async () => await storage.SaveRunAsync(new ReportHistoryRunSnapshot()),
            Throws.InvalidOperationException.With.Message.EqualTo("no such host"));
    }

    private sealed class SlowStorage : IReportHistoryStorage
    {
        public string? Error { get; init; }

        public List<string> Calls { get; } = [];

        public async Task InitializeAsync(CancellationToken ct = default)
        {
            Write("initializing");
            await Task.Delay(50, ct);
            if (Error != null) throw new InvalidOperationException(Error);
            Write("initialized");
        }

        public Task SaveRunAsync(ReportHistoryRunSnapshot snapshot, CancellationToken ct = default)
        {
            Write("save");
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ReportHistoryRunSnapshot>> GetRecentRunsAsync(int count, CancellationToken ct = default)
        {
            Write("get");
            return Task.FromResult<IReadOnlyList<ReportHistoryRunSnapshot>>([]);
        }

        private void Write(string call)
        {
            lock (Calls) Calls.Add(call);
        }
    }
}
