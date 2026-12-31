using Ohirok.PersistentCleanup;

namespace PersistentCleanupSqliteExample.Bindings;

[Binding]
public class CleanupActions
{
    private static readonly Dictionary<string, int> _attemptCounts = [];

    public static List<string> ExecutionOrder { get; } = [];
    public static int GetAttemptCount(string key) => _attemptCounts.GetValueOrDefault(key);

    [Cleanup("DeleteTempUser")]
    public void DeleteTempUser(string userId) => ExecutionOrder.Add(userId);

    [Cleanup("RemoveTempFile")]
    public static void RemoveTempFile(string path) => ExecutionOrder.Add(path);

    [Cleanup("DeleteUndeletableResource")]
    public static void DeleteUndeletableResource(string resourceId)
    {
        _attemptCounts[resourceId] = _attemptCounts.GetValueOrDefault(resourceId) + 1;
        throw new InvalidOperationException($"Simulated failure deleting {resourceId}");
    }
}
