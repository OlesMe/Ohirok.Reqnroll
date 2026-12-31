using System.Runtime.ExceptionServices;

namespace Ohirok.SharedContexts;

/// <summary>The one run of a <c>#once</c> Background: the first scenario that reaches a step method of it runs all of them,
/// the others wait for each step's result.</summary>
internal sealed class OnceRun
{
    private readonly object _gate = new();
    private readonly List<TaskCompletionSource<ExceptionDispatchInfo?>> _steps = [];
    private readonly Dictionary<int, ExceptionDispatchInfo> _failures = [];
    private object? _owner;
    private bool _over;

    /// <summary>The scenario that ran the steps.</summary>
    public string Scenario { get; private set; } = "";

    /// <summary>Whether the scenario runs the steps itself: it is the first to ask.</summary>
    /// <param name="scenario">Tells the scenarios apart.</param>
    /// <param name="title">The name others show when they refer to it.</param>
    /// <param name="taken">Called for the scenario that becomes the one to run them.</param>
    public bool IsRunBy(object scenario, string title, Action taken)
    {
        lock (_gate)
        {
            if (_owner != null) return ReferenceEquals(_owner, scenario);
            _owner = scenario;
            Scenario = title;
        }
        taken();
        return true;
    }

    public void Passed(int step)
    {
        TaskCompletionSource<ExceptionDispatchInfo?> source;
        lock (_gate)
        {
            _failures.Remove(step);
            source = Source(step);
        }
        source.TrySetResult(null);
    }

    /// <summary>A failure is kept until the scenario ends: a retry may still turn it into a pass.</summary>
    public void Failed(int step, Exception error)
    {
        lock (_gate) _failures[step] = ExceptionDispatchInfo.Capture(error);
    }

    /// <summary>The scenario that ran the steps is over: what did not pass by now has failed or was never reached.</summary>
    public void End()
    {
        List<(TaskCompletionSource<ExceptionDispatchInfo?> Source, ExceptionDispatchInfo Error)> open = [];
        lock (_gate)
        {
            _over = true;
            for (var step = 0; step < _steps.Count; step++)
                if (!_steps[step].Task.IsCompleted) open.Add((_steps[step], ErrorOf(step)));
        }
        foreach (var (source, error) in open) source.TrySetResult(error);
    }

    /// <summary>Waits for the step and throws what it failed with.</summary>
    public async Task WaitAsync(int step)
    {
        Task<ExceptionDispatchInfo?> result;
        lock (_gate)
        {
            var source = Source(step);
            if (_over && !source.Task.IsCompleted) source.TrySetResult(ErrorOf(step));
            result = source.Task;
        }
        (await result.ConfigureAwait(false))?.Throw();
    }

    private TaskCompletionSource<ExceptionDispatchInfo?> Source(int step)
    {
        while (_steps.Count <= step) _steps.Add(new(TaskCreationOptions.RunContinuationsAsynchronously));
        return _steps[step];
    }

    private ExceptionDispatchInfo ErrorOf(int step) => _failures.TryGetValue(step, out var failure)
        ? failure
        : ExceptionDispatchInfo.Capture(new InvalidOperationException(
            $"The Background runs once, in the scenario \"{Scenario}\", and that scenario stopped before this step."));
}
