using System.Runtime.CompilerServices;
using NUnit.Framework;
using Ohirok.PersistentCleanup;
using Ohirok.PersistentCleanup.Sqlite.ReqnrollPlugin;
using Reqnroll;

namespace PersistentCleanupDefaultsNUnitTests
{
    [Binding]
    public static class Leftovers
    {
        private const string Database = "defaults-cleanup.db";
        private static volatile bool _deleted;
        private static bool _deletedBeforeHooks;

        // Leaves a record as a run that was killed would, before Reqnroll starts.
        [ModuleInitializer]
        internal static void LeaveOne()
        {
            File.Delete(Database);
            var storage = new SqliteCleanupStorage(Database, true);
            storage.InitializeAsync().GetAwaiter().GetResult();
            storage.SaveAsync(new CleanupRecord
            {
                Id = "leftover",
                TypeName = typeof(Leftovers).FullName,
                MethodKey = nameof(DeleteSlowly),
                Signature = string.Empty,
                ArgumentsJson = "[]",
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                Status = CleanupStatus.Pending,
                MaxRetries = 1,
            }).GetAwaiter().GetResult();
        }

        // Slow, so that a run which does not wait for it gets to the scenario first.
        [Cleanup]
        public static async Task DeleteSlowly()
        {
            await Task.Delay(500);
            _deleted = true;
        }

        [BeforeTestRun]
        public static void Remember() => _deletedBeforeHooks = _deleted;

        [Then("the leftover was deleted before the hooks of the project")]
        public static void ThenDeleted() => Assert.That(_deletedBeforeHooks, Is.True);
    }
}
