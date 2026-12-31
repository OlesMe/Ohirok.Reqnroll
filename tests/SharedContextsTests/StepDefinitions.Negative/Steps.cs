using Ohirok.SharedContexts;
using Reqnroll;

namespace SharedContextsTests;

[Binding]
public sealed class Steps
{
    private static int _hook;
    private static int _step;

    [BeforeRule("@broken")]
    public static void Break() => throw new InvalidOperationException($"the server is down, try {++_hook}");

    [Then("nothing is wrong")]
    [Given("the first step passes")]
    public void Pass() { }

    [Given("the second step fails")]
    public void Fail() => throw new InvalidOperationException($"the import failed, try {++_step}");

    [Given("the third step is not reached")]
    public void NotReached() => throw new InvalidOperationException("reached");
}
