using System.Text.Json.Serialization;
using Ohirok.PluginChains.Common;

namespace Ohirok.Secrets;

/// <summary>The <c>secrets</c> section of <c>reqnroll.json</c>.</summary>
public sealed class SecretsSection
{
    /// <summary>The shortest value that is hidden.</summary>
    [JsonPropertyName("minLength")]
    public int MinLength { get; set; } = 6;
}

internal static class SecretsConfig
{
    public static SecretsSection Section => PluginConfigProvider.GetSection<SecretsSection>("secrets");
}
