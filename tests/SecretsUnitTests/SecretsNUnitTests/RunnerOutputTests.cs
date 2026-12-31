using NUnit.Framework;
using Ohirok.Secrets;
using Reqnroll;
using Reqnroll.Infrastructure;
using Reqnroll.Tracing;

namespace SecretsNUnitTests;

/// <summary>The containers of Reqnroll itself, with the plugin found in the output folder as in a test project.</summary>
[TestFixture]
public class RunnerOutputTests
{
    private const string Secret = "tok-0123456789";

    [Test]
    public void Errors_And_Output_Reach_The_Runner_Masked()
    {
        TestSecrets.Clear();
        TestSecrets.Hide(Secret);
        var builder = new ContainerBuilder();
        using var global = builder.CreateGlobalContainer(typeof(RunnerOutputTests).Assembly);
        using var thread = builder.CreateTestThreadContainer(global);
        var written = new Written();
        thread.RegisterInstanceAs<ITraceListener>(written);

        thread.Resolve<ITestTracer>().TraceError(new InvalidOperationException($"no user with {Secret}"), TimeSpan.Zero);
        thread.Resolve<IReqnrollOutputHelper>().WriteLine($"signing in with {Secret}");

        Assert.That(written.Lines, Has.Some.Contains("no user with ***"));
        Assert.That(written.Lines, Has.Some.EqualTo("signing in with ***"));
        Assert.That(written.Lines, Has.None.Contains(Secret));
    }

    [Test]
    public void The_Engine_Gives_The_Runner_A_Masked_Error()
    {
        TestSecrets.Clear();
        TestSecrets.Hide(Secret);
        var builder = new ContainerBuilder();
        using var global = builder.CreateGlobalContainer(typeof(RunnerOutputTests).Assembly);
        using var thread = builder.CreateTestThreadContainer(global);

        Assert.That(thread.Resolve<ITestExecutionEngine>(), Is.TypeOf<MaskingExecutionEngine>());
    }

    private sealed class Written : ITraceListener
    {
        public List<string> Lines { get; } = [];

        public void WriteTestOutput(string message) => Lines.Add(message);

        public void WriteToolOutput(string message) => Lines.Add(message);
    }
}
