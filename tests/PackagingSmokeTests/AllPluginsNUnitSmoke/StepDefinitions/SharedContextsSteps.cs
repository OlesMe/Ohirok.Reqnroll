using NUnit.Framework;
using Ohirok.SharedContexts;
using Reqnroll;

namespace AllPluginsSmoke.StepDefinitions;

[Binding]
public sealed class SharedContextsHooks
{
    private static int _opened;

    [BeforeRule]
    public static void Open(RuleContext rule) => rule.Set(++_opened, "opened");
}

[Binding]
[Scope(Feature = "Shared contexts from the package")]
public sealed class SharedContextsSteps(RuleContext rule)
{
    private static int _counted;

    [Given("the stock is counted")]
    public void Count() => rule.Set(++_counted, "counted");

    [Then("the rule was opened and counted once")]
    public void Once()
    {
        Assert.That(rule.Get<int>("opened"), Is.EqualTo(1));
        Assert.That(rule.Get<int>("counted"), Is.EqualTo(1));
    }
}
