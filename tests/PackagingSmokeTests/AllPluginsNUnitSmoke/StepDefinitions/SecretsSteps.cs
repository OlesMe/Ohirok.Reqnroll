using NUnit.Framework;
using NUnit.Framework.Internal;
using Ohirok.Secrets;
using Reqnroll;

namespace AllPluginsSmoke.StepDefinitions;

[Binding]
public sealed class SecretsSteps(IReqnrollOutputHelper output)
{
    [BeforeTestRun]
    public static void Hide() => TestSecrets.Hide("smoke-secret-" + "value");

    [Given("a user signs in with {string}")]
    public void SignIn(string password) => output.WriteLine($"password: {password}");

    [Then("the output of the test has stars in place of the value")]
    public void OutputIsMasked()
    {
        var written = TestExecutionContext.CurrentContext.CurrentResult.Output;
        Assert.That(written, Does.Contain("password: ***").And.Contain("signs in with \"***\""));
        Assert.That(written, Does.Not.Contain("smoke-secret-value"));
    }
}
