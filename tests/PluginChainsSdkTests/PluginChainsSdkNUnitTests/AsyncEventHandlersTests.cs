using NUnit.Framework;
using Ohirok.PluginChains.Common;
using Reqnroll.Events;

namespace PluginChainsSdkNUnitTests
{
    public class AsyncEventHandlersTests
    {
        [Test]
        public async Task The_event_is_published_when_the_handler_has_ended()
        {
            var ended = false;
            var publisher = new TestThreadExecutionEventPublisher();
            publisher.AddAsyncHandler<TestRunStartedEvent>(async _ =>
            {
                await Task.Delay(100);
                ended = true;
            });

            await publisher.PublishEventAsync(new TestRunStartedEvent());

            Assert.That(ended, Is.True);
        }

        [Test]
        public void A_failure_of_the_handler_reaches_the_publisher()
        {
            var publisher = new TestThreadExecutionEventPublisher();
            publisher.AddAsyncHandler<TestRunStartedEvent>(async _ =>
            {
                await Task.Yield();
                throw new InvalidOperationException("from the handler");
            });

            Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishEventAsync(new TestRunStartedEvent()));
        }
    }
}
