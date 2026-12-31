using System.Runtime.ExceptionServices;
using Ohirok.CustomBindings;
using Reqnroll.BoDi;

namespace Ohirok.SharedContexts;

/// <summary>A feature or a rule: opened once by whichever scenario comes first, while the others wait, and closed
/// once.</summary>
internal sealed class SharedLevel<TContext> where TContext : SharedContext
{
    // The hooks run on whatever test thread comes first or last, so their classes live in a container of the level.
    private readonly ObjectContainer _container;
    private readonly TaskCompletionSource<ExceptionDispatchInfo?> _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly string _openingEvent;
    private readonly string _closingEvent;
    private readonly string[] _states;
    private int _taken;

    public SharedLevel(TContext context, IObjectContainer parent, string openingEvent, string closingEvent, IEnumerable<string> tags)
    {
        Context = context;
        _openingEvent = openingEvent;
        _closingEvent = closingEvent;
        var states = new List<string>();
        CustomHookStates.AddTags(states, tags, '@');
        _states = [.. states];
        _container = new ObjectContainer(parent);
        _container.RegisterInstanceAs(context);
    }

    public TContext Context { get; }

    public IObjectContainer Container => _container;

    public OnceRun Background { get; } = new();

    /// <summary>Opens the level, or waits until it is open. A failed hook fails everyone who comes, with the same error.</summary>
    /// <returns>True for the caller that opened it.</returns>
    public async Task<bool> OpenAsync()
    {
        if (Interlocked.Exchange(ref _taken, 1) != 0)
        {
            (await _opened.Task.ConfigureAwait(false))?.Throw();
            return false;
        }

        ExceptionDispatchInfo? failure = null;
        try
        {
            await RunOpeningHooksAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            failure = ExceptionDispatchInfo.Capture(ex);
        }
        _opened.SetResult(failure);
        failure?.Throw();
        return true;
    }

    /// <summary>Runs every closing hook, also after a failed one, then disposes the values and the hook classes.</summary>
    public async Task<List<Exception>> CloseAsync()
    {
        var errors = new List<Exception>();
        var provider = _container.Resolve<ICustomBindingProvider>();
        foreach (var hook in provider.GetHooksForEvent(_closingEvent).ToList())
        {
            try
            {
                await CustomHookRunner.RunAsync(provider, _closingEvent, _container, Context, () => _states,
                    accept: other => ReferenceEquals(other, hook)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        }

        errors.AddRange(Context.DisposeValues());
        _container.Dispose();
        return errors;
    }

    // A method of its own: the right to write ends when it returns.
    private async Task RunOpeningHooksAsync()
    {
        Context.LetWrite();
        await CustomHookRunner.RunAsync(_container.Resolve<ICustomBindingProvider>(), _openingEvent, _container, Context,
            () => _states).ConfigureAwait(false);
    }
}
