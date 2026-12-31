using System.Security.Cryptography;
using System.Text;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace Ohirok.Reporting.History.MongoDb.ReqnrollPlugin;

public sealed class MongoDbHistoryStorage : IReportHistoryStorage
{
    private readonly IMongoCollection<MongoHistoryRun> _collection;

    public MongoDbHistoryStorage(
        string connectionString,
        string databaseName = "ReportHistoryDb",
        string collectionName = "ReportHistoryRuns")
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be empty", nameof(connectionString));

        _collection = new MongoClient(connectionString).GetDatabase(databaseName).GetCollection<MongoHistoryRun>(collectionName);
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var runAtIndex = Builders<MongoHistoryRun>.IndexKeys.Descending(r => r.RunAt);

        await _collection.Indexes.CreateOneAsync(
            new CreateIndexModel<MongoHistoryRun>(runAtIndex),
            cancellationToken: ct);
    }

    /// <summary>A run that has an id is one document, whose <c>_id</c> is made of that id. When it is there already, the two
    /// are merged (see <see cref="ReportHistorySnapshotMerger"/>). Jobs of one pipeline save their part of the same run at
    /// the same time: the second insert of a run fails on its <c>_id</c>, a replacement expects the version that was read,
    /// and the job that was slower starts again with what the other one wrote. No transaction: a standalone server has
    /// none.</summary>
    public async Task SaveRunAsync(ReportHistoryRunSnapshot snapshot, CancellationToken ct = default)
    {
        if (snapshot.RunId == null)
        {
            await _collection.InsertOneAsync(ToMongoRun(snapshot, ObjectId.GenerateNewId(), 1), cancellationToken: ct);
            return;
        }

        var id = IdOf(snapshot.RunId);
        while (!await TrySaveAsync(snapshot, id, ct))
        {
            // Another job was faster.
        }
    }

    private async Task<bool> TrySaveAsync(ReportHistoryRunSnapshot snapshot, ObjectId id, CancellationToken ct)
    {
        var existing = await _collection.Find(r => r._id == id).FirstOrDefaultAsync(ct);
        if (existing == null)
        {
            try
            {
                await _collection.InsertOneAsync(ToMongoRun(snapshot, id, 1), cancellationToken: ct);
                return true;
            }
            catch (MongoWriteException e) when (e.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                return false;
            }
        }

        var merged = ReportHistorySnapshotMerger.Merge(FromMongoRun(existing), snapshot);
        var result = await _collection.ReplaceOneAsync(
            r => r._id == id && r.Version == existing.Version,
            ToMongoRun(merged, id, existing.Version + 1),
            cancellationToken: ct);
        return result.MatchedCount == 1;
    }

    private static ObjectId IdOf(string runId)
    {
        using var sha = SHA256.Create();
        return new ObjectId([.. sha.ComputeHash(Encoding.UTF8.GetBytes(runId)).Take(12)]);
    }

    public async Task<IReadOnlyList<ReportHistoryRunSnapshot>> GetRecentRunsAsync(int count, CancellationToken ct = default)
    {
        var mongoRuns = await _collection
            .Find(FilterDefinition<MongoHistoryRun>.Empty)
            .SortByDescending(r => r.RunAt)
            .Limit(count)
            .ToListAsync(ct);

        return [.. mongoRuns.Select(FromMongoRun)];
    }

    private static MongoHistoryRun ToMongoRun(ReportHistoryRunSnapshot snapshot, ObjectId id, int version)
    {
        return new MongoHistoryRun
        {
            _id = id,
            Version = version,
            RunAt = snapshot.RunAt.UtcDateTime,
            RunId = snapshot.RunId,
            RunUrl = snapshot.RunUrl,
            Scenarios = snapshot.Scenarios.Select(s => new MongoHistoryScenarioOutcome
            {
                ScenarioKey = s.ScenarioKey,
                ScenarioName = s.ScenarioName,
                Outcome = (int)s.Outcome,
                SnapshotJson = s.SnapshotJson
            }).ToList()
        };
    }

    private static ReportHistoryRunSnapshot FromMongoRun(MongoHistoryRun mongoRun)
    {
        return new ReportHistoryRunSnapshot
        {
            RunAt = new DateTimeOffset(mongoRun.RunAt, TimeSpan.Zero),
            RunId = mongoRun.RunId,
            RunUrl = mongoRun.RunUrl,
            Scenarios = mongoRun.Scenarios.Select(s => new ReportHistoryScenarioOutcome
            {
                ScenarioKey = s.ScenarioKey,
                ScenarioName = s.ScenarioName,
                Outcome = (RunOutcome)s.Outcome,
                SnapshotJson = s.SnapshotJson
            }).ToList()
        };
    }
}

internal class MongoHistoryRun
{
    [BsonId]
    public ObjectId _id { get; set; }

    /// <summary>Goes up with every replacement.</summary>
    public int Version { get; set; }

    public DateTime RunAt { get; set; }
    public string? RunId { get; set; }
    public string? RunUrl { get; set; }
    public List<MongoHistoryScenarioOutcome> Scenarios { get; set; } = [];
}

internal class MongoHistoryScenarioOutcome
{
    public string ScenarioKey { get; set; } = string.Empty;
    public string ScenarioName { get; set; } = string.Empty;
    public int Outcome { get; set; }
    public string? SnapshotJson { get; set; }
}
