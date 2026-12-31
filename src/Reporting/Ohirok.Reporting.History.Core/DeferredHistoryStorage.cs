namespace Ohirok.Reporting.History
{
    /// <summary>Creates and initializes a storage before its first use. A database that cannot be reached fails that call,
    /// and not the start of the test run.</summary>
    internal sealed class DeferredHistoryStorage(Func<IReportHistoryStorage> create) : IReportHistoryStorage
    {
        private readonly Lazy<Task<IReportHistoryStorage>> _ready = new(async () =>
        {
            var storage = create();
            await storage.InitializeAsync().ConfigureAwait(false);
            return storage;
        });

        public Task InitializeAsync(CancellationToken ct = default) => _ready.Value;

        public async Task SaveRunAsync(ReportHistoryRunSnapshot snapshot, CancellationToken ct = default)
            => await (await _ready.Value.ConfigureAwait(false)).SaveRunAsync(snapshot, ct).ConfigureAwait(false);

        public async Task<IReadOnlyList<ReportHistoryRunSnapshot>> GetRecentRunsAsync(int count, CancellationToken ct = default)
            => await (await _ready.Value.ConfigureAwait(false)).GetRecentRunsAsync(count, ct).ConfigureAwait(false);
    }
}
