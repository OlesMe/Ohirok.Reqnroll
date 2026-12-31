using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;

namespace Ohirok.Reporting.History.CosmosDb.ReqnrollPlugin;

public sealed class CosmosDbHistoryStorage : IReportHistoryStorage
{
    private readonly CosmosClient _client;
    private readonly string _databaseId;
    private readonly string _containerId;

    private Container Container
    {
        get => field ?? throw new InvalidOperationException($"{nameof(InitializeAsync)} has to be called first.");
        set;
    }

    public CosmosDbHistoryStorage(
        string connectionString,
        string databaseId = "ReportHistoryDb",
        string containerId = "ReportHistoryRuns")
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be empty", nameof(connectionString));

        _client = new CosmosClient(connectionString);
        _databaseId = databaseId;
        _containerId = containerId;
    }

    // Each run document is its own partition (no natural per-run grouping key exists once a document
    // holds N scenarios) - see this plugin's README for the resulting cross-partition query tradeoff.
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var database = await _client.CreateDatabaseIfNotExistsAsync(_databaseId, cancellationToken: ct);
        var containerResponse = await database.Database.CreateContainerIfNotExistsAsync(
            _containerId,
            "/id",
            cancellationToken: ct);

        Container = containerResponse.Container;
    }

    /// <summary>A run that has an id is one document, whose <c>id</c> (its partition key too) is made of that id. When it is
    /// there already, the two are merged (see <see cref="ReportHistorySnapshotMerger"/>). Jobs of one pipeline save their
    /// part of the same run at the same time: the second creation of a run is a conflict, a replacement expects the ETag
    /// that was read, and the job that was slower starts again with what the other one wrote.</summary>
    public async Task SaveRunAsync(ReportHistoryRunSnapshot snapshot, CancellationToken ct = default)
    {
        if (snapshot.RunId == null)
        {
            var id = Guid.NewGuid().ToString();
            await Container.CreateItemAsync(ToCosmosRun(snapshot, id), new PartitionKey(id), cancellationToken: ct);
            return;
        }

        var runDocumentId = IdOf(snapshot.RunId);
        while (!await TrySaveAsync(snapshot, runDocumentId, ct))
        {
            // Another job was faster.
        }
    }

    private async Task<bool> TrySaveAsync(ReportHistoryRunSnapshot snapshot, string id, CancellationToken ct)
    {
        var partition = new PartitionKey(id);
        try
        {
            var existing = await ReadAsync(id, partition, ct);
            if (existing == null)
            {
                await Container.CreateItemAsync(ToCosmosRun(snapshot, id), partition, cancellationToken: ct);
                return true;
            }

            var merged = ReportHistorySnapshotMerger.Merge(FromCosmosRun(existing.Resource), snapshot);
            await Container.ReplaceItemAsync(ToCosmosRun(merged, id), id, partition,
                new ItemRequestOptions { IfMatchEtag = existing.ETag }, ct);
            return true;
        }
        catch (CosmosException e) when (e.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed)
        {
            return false;
        }
    }

    private async Task<ItemResponse<CosmosHistoryRun>?> ReadAsync(string id, PartitionKey partition, CancellationToken ct)
    {
        try
        {
            return await Container.ReadItemAsync<CosmosHistoryRun>(id, partition, cancellationToken: ct);
        }
        catch (CosmosException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    // A run id may hold characters that an id of Cosmos DB cannot, such as a slash.
    private static string IdOf(string runId)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(runId))).Replace("-", "");
    }

    // No partition-key filter is available (each run is its own partition), so this is inherently a
    // cross-partition query - see this plugin's README.
    public async Task<IReadOnlyList<ReportHistoryRunSnapshot>> GetRecentRunsAsync(int count, CancellationToken ct = default)
    {
        var query = Container.GetItemLinqQueryable<CosmosHistoryRun>()
            .OrderByDescending(r => r.RunAt)
            .Take(count)
            .ToFeedIterator();

        var runs = new List<ReportHistoryRunSnapshot>();
        while (query.HasMoreResults)
        {
            var response = await query.ReadNextAsync(ct);
            runs.AddRange(response.Select(FromCosmosRun));
        }

        return runs;
    }

    private static CosmosHistoryRun ToCosmosRun(ReportHistoryRunSnapshot snapshot, string id)
    {
        return new CosmosHistoryRun
        {
            id = id,
            RunAt = snapshot.RunAt.UtcDateTime,
            RunId = snapshot.RunId,
            RunUrl = snapshot.RunUrl,
            Scenarios = snapshot.Scenarios.Select(s => new CosmosHistoryScenarioOutcome
            {
                ScenarioKey = s.ScenarioKey,
                ScenarioName = s.ScenarioName,
                Outcome = (int)s.Outcome,
                SnapshotJson = s.SnapshotJson
            }).ToList()
        };
    }

    private static ReportHistoryRunSnapshot FromCosmosRun(CosmosHistoryRun cosmosRun)
    {
        return new ReportHistoryRunSnapshot
        {
            RunAt = new DateTimeOffset(cosmosRun.RunAt, TimeSpan.Zero),
            RunId = cosmosRun.RunId,
            RunUrl = cosmosRun.RunUrl,
            Scenarios = cosmosRun.Scenarios.Select(s => new ReportHistoryScenarioOutcome
            {
                ScenarioKey = s.ScenarioKey,
                ScenarioName = s.ScenarioName,
                Outcome = (RunOutcome)s.Outcome,
                SnapshotJson = s.SnapshotJson
            }).ToList()
        };
    }
}

internal class CosmosHistoryRun
{
    public string id { get; set; } = string.Empty; // Cosmos DB requires lowercase 'id'; also this run's partition key.
    public DateTime RunAt { get; set; }
    public string? RunId { get; set; }
    public string? RunUrl { get; set; }
    public List<CosmosHistoryScenarioOutcome> Scenarios { get; set; } = new List<CosmosHistoryScenarioOutcome>();
}

internal class CosmosHistoryScenarioOutcome
{
    public string ScenarioKey { get; set; } = string.Empty;
    public string ScenarioName { get; set; } = string.Empty;
    public int Outcome { get; set; }
    public string? SnapshotJson { get; set; }
}
