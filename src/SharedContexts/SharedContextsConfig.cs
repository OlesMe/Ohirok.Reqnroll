using System.Text.Json.Serialization;
using Ohirok.PluginChains.Common;

namespace Ohirok.SharedContexts;

/// <summary>The <c>sharedContexts</c> section of <c>reqnroll.json</c>.</summary>
public sealed class SharedContextsSection
{
    /// <summary>The hashtag above a Background that makes it run once.</summary>
    [JsonPropertyName("onceHashtag")]
    public string OnceHashtag { get; set; } = "once";
}

internal static class SharedContextsConfig
{
    public static SharedContextsSection Section => PluginConfigProvider.GetSection<SharedContextsSection>("sharedContexts");
}
