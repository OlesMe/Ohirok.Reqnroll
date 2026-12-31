using System.Collections.Concurrent;
using Ohirok.PluginChains.Common;
using Reqnroll;

namespace Ohirok.SharedContexts;

/// <summary>
/// Values that the scenarios of a feature or a rule share, on every test thread. They are written while the feature or
/// the rule opens, by its opening hooks and the steps of its <c>#once</c> Background, and only read after that.
/// </summary>
public abstract class SharedContext
{
    // The context that the code running now may write to.
    private static readonly CallLocal<SharedContext> Writable = new();

    private readonly ConcurrentDictionary<string, object?> _values = new();
    private readonly List<object> _written = [];

    private protected SharedContext() { }

    /// <summary>Stores a value under its type.</summary>
    public void Set<T>(T value) => Set(value, KeyOf<T>());

    /// <summary>Stores a value under a key.</summary>
    /// <exception cref="InvalidOperationException">The context is not being opened by the calling code.</exception>
    public void Set<T>(T value, string key)
    {
        if (!ReferenceEquals(Writable.Value, this))
            throw new InvalidOperationException(
                $"\"{key}\" cannot be put into the shared context of {Description} here: it is only read once {Description} is open. "
                + $"Put the value there in a [{OpeningHook}] hook or in a step of a Background marked #once. "
                + "Something the scenarios change together goes there as a thread-safe object.");

        _values[key] = value;
        if (value is null) return;
        lock (_written) _written.Add(value);
    }

    /// <summary>The value stored under its type.</summary>
    public T Get<T>() => Get<T>(KeyOf<T>());

    /// <summary>The value stored under a key.</summary>
    /// <exception cref="KeyNotFoundException">Nothing is stored under the key.</exception>
    public T Get<T>(string key) => TryGet<T>(key, out var value)
        ? value!
        : throw new KeyNotFoundException($"The shared context of {Description} has no \"{key}\".");

    /// <summary>The value stored under its type, if there is one.</summary>
    public bool TryGet<T>(out T? value) => TryGet(KeyOf<T>(), out value);

    /// <summary>The value stored under a key, if there is one.</summary>
    public bool TryGet<T>(string key, out T? value)
    {
        var found = _values.TryGetValue(key, out var stored);
        value = found ? (T?)stored : default;
        return found;
    }

    internal abstract string Description { get; }

    private protected abstract string OpeningHook { get; }

    /// <summary>Lets the calling method and what it calls write, until that method returns.</summary>
    internal void LetWrite() => Writable.Value = this;

    /// <summary>Disposes the values that can be, the last written first, each once.</summary>
    internal List<Exception> DisposeValues()
    {
        object[] written;
        lock (_written) written = [.. _written];

        var errors = new List<Exception>();
        var disposed = new HashSet<object>(ReferenceComparer.Instance);
        foreach (var value in Enumerable.Reverse(written))
        {
            if (value is not IDisposable disposable || !disposed.Add(value)) continue;
            try
            {
                disposable.Dispose();
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        }
        return errors;
    }

    private static string KeyOf<T>() => typeof(T).FullName!;
}

/// <summary>What the scenarios of a feature share on all test threads. Reqnroll's <see cref="FeatureContext"/> is another
/// one for each thread. Take it in the constructor of a binding class or as a parameter of a hook.</summary>
public sealed class SharedFeatureContext : SharedContext
{
    internal SharedFeatureContext(FeatureInfo featureInfo) => FeatureInfo = featureInfo;

    public FeatureInfo FeatureInfo { get; }

    internal override string Description => $"the feature \"{FeatureInfo.Title}\"";

    private protected override string OpeningHook => "BeforeFeatureOnce";
}

/// <summary>What the scenarios of a rule share on all test threads. Take it in the constructor of a binding class or as a
/// parameter of a hook. A scenario outside a rule has none.</summary>
public sealed class RuleContext : SharedContext
{
    internal RuleContext(RuleInfo ruleInfo, SharedFeatureContext feature)
    {
        RuleInfo = ruleInfo;
        Feature = feature;
    }

    public RuleInfo RuleInfo { get; }

    /// <summary>The shared context of the rule's feature.</summary>
    public SharedFeatureContext Feature { get; }

    internal override string Description => $"the rule \"{RuleInfo.Title}\"";

    private protected override string OpeningHook => "BeforeRule";
}
