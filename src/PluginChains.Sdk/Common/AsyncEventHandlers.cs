using System;
using System.Threading.Tasks;
using Reqnroll.Events;

namespace Ohirok.PluginChains.Common
{
    /// <summary>Asynchronous handlers of execution events.</summary>
    public static class AsyncEventHandlers
    {
        /// <summary>
        /// Adds a handler that Reqnroll waits for. An <c>async</c> lambda given to <c>AddHandler</c> becomes
        /// <c>async void</c>: nothing waits for it, and its exception ends the process.
        /// <para>It runs before the handlers of <c>AddHandler</c>, and maybe before Reqnroll's formatters have seen the event: do
        /// not write output of a step from a handler of its start.</para>
        /// </summary>
        public static void AddAsyncHandler<TEvent>(this ITestThreadExecutionEventPublisher publisher, Func<TEvent, Task> handler)
            where TEvent : IExecutionEvent
        {
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            publisher.AddListener(new Listener<TEvent>(handler));
        }

        private sealed class Listener<TEvent>(Func<TEvent, Task> handler) : IAsyncExecutionEventListener
        {
            public Task OnEventAsync(IExecutionEvent executionEvent)
                => executionEvent is TEvent expected ? handler(expected) : Task.CompletedTask;
        }
    }
}
