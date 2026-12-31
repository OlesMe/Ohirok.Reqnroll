namespace Ohirok.PersistentCleanup.PostgreSql.ReqnrollPlugin;

internal sealed class PostgreSqlCleanupConfig : CleanupConfigBase
{
    public string ConnectionString { get; set; } = string.Empty;
}

internal static class PostgreSqlConfigHelper
{
    public static PostgreSqlCleanupConfig Config =>
        field ??= CleanupConfigHelper.GetConfig<PostgreSqlCleanupConfig>();
}
