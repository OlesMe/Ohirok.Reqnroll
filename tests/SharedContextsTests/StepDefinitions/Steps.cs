using System.Collections.Concurrent;
using Ohirok.SharedContexts;
using Reqnroll;
using Reqnroll.BoDi;

namespace SharedContextsTests;

public sealed record Warehouse(int Items) : IDisposable
{
    public void Dispose() => Journal.Write("Shared feature", "warehouse disposed");
}

public sealed record PaidOrder(string Number) : IDisposable
{
    public void Dispose() => Journal.Write("Shared feature", "order disposed");
}

/// <summary>What happened in each feature, in order, on all threads.</summary>
public static class Journal
{
    private static readonly ConcurrentQueue<(string Feature, string Entry)> Entries = new();

    public static void Write(string feature, string entry) => Entries.Enqueue((feature, entry));

    public static string[] Of(string feature) => [.. Entries.Where(e => e.Feature == feature).Select(e => e.Entry)];

    public static int Count(string feature, string entry) => Of(feature).Count(e => e == entry);
}

[Binding]
public sealed class Hooks
{
    private const string Feature = "Shared feature";

    [BeforeFeatureOnce("@warehouse")]
    public static async Task OpenFeature(SharedFeatureContext feature)
    {
        await Task.Delay(100);
        feature.Set(new List<string> { "opened" }, "log");
        Journal.Write(feature.FeatureInfo.Title, "feature opened");
    }

    // On every test thread, after the shared feature is open.
    [BeforeFeature("@warehouse")]
    public static void BeforeFeature(SharedFeatureContext feature) => Same(1, feature.Get<List<string>>("log").Count);

    [AfterFeature("@warehouse")]
    public static void AfterFeature(SharedFeatureContext feature)
    {
        Same(1, feature.Get<List<string>>("log").Count);
        Journal.Write(feature.FeatureInfo.Title, "thread finished");
    }

    [AfterFeatureOnce("@warehouse")]
    public void CloseFeature(SharedFeatureContext feature)
    {
        Same(100, feature.Get<Warehouse>().Items);
        Journal.Write(feature.FeatureInfo.Title, "feature closed");
    }

    [BeforeRule]
    public async Task OpenRule(RuleContext rule, SharedFeatureContext feature)
    {
        await Task.Delay(100);
        if (!ReferenceEquals(rule.Feature, feature)) throw new InvalidOperationException("another feature context");
        rule.Set(rule.RuleInfo.Title, "title");
        Journal.Write(feature.FeatureInfo.Title, "opened " + rule.RuleInfo.Title);
    }

    [BeforeRule("@refunds", Order = 20000)]
    public static void OnlyRefunds(RuleContext rule) => rule.Set(true, "@refunds");

    [AfterRule("@refunds")]
    public void CloseRule(RuleContext rule)
    {
        Same("paid", rule.Get<PaidOrder>().Number);
        Journal.Write(Feature, "closed " + rule.RuleInfo.Title);
    }

    /// <summary>The end of the feature happens after its last scenario, so only the end of the run can look at it.</summary>
    [AfterTestRun]
    public static void CheckTheOrderOfClosing()
    {
        var journal = Journal.Of(Feature);
        string[] end = [.. journal.Where(e => e != "thread finished").Reverse().Take(5).Reverse()];
        string[] expected = ["closed Refunds", "order disposed", "feature closed", "warehouse disposed"];
        if (!end.Skip(1).SequenceEqual(expected))
            throw new InvalidOperationException("Closed in another order: " + string.Join(", ", journal));
        if (Array.LastIndexOf(journal, "thread finished") > Array.IndexOf(journal, "feature closed"))
            throw new InvalidOperationException("A thread finished after the shared feature: " + string.Join(", ", journal));
        Console.WriteLine("Closing checked: " + string.Join(", ", journal));
    }

    internal static void Same<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected {expected}, was {actual}.");
    }
}

[Binding]
public sealed class Steps(SharedFeatureContext feature, FeatureContext featureContext, IObjectContainer container)
{
    private static int _counted;
    private Exception? _refused;
    private bool _till;

    private string Title => featureContext.FeatureInfo.Title;

    private RuleContext Rule => container.Resolve<RuleContext>();

    [Given("the warehouse is filled")]
    public async Task FillWarehouse()
    {
        await Task.Delay(200);
        feature.Set(new Warehouse(100));
        Journal.Write(Title, "filled");
    }

    [Given("the warehouse is counted at the second try")]
    public void Count()
    {
        if (Interlocked.Increment(ref _counted) == 1) throw new InvalidOperationException("the first count fails");
        feature.Set(feature.Get<Warehouse>().Items, "count");
    }

    [Then("the feature was opened once")]
    public void OpenedOnce() => Hooks.Same(1, Journal.Count(Title, "feature opened"));

    [Then("the warehouse was filled once")]
    public void FilledOnce() => Hooks.Same(1, Journal.Count(Title, "filled"));

    [Then("{int} items were counted")]
    public void Counted(int items)
    {
        Hooks.Same(items, feature.Get<int>("count"));
        Hooks.Same(2, _counted);
    }

    [When("the scenario writes into the shared context of the feature")]
    public void WriteToFeature() => _refused = Refused(() => feature.Set(1, "scenario"));

    [When("the scenario writes into the context of the rule")]
    public void WriteToRule() => _refused = Refused(() => Rule.Set(1, "scenario"));

    [Then("the write is refused for {string}")]
    public void WriteRefused(string where)
    {
        if (_refused?.Message.Contains(where) != true) throw new InvalidOperationException("was: " + _refused?.Message);
        Hooks.Same(false, feature.TryGet<int>("scenario", out _));
    }

    [Then("asking for the rule context fails")]
    public void NoRule()
    {
        var error = Refused(() => _ = Rule);
        if (error?.ToString().Contains("is not in a rule") != true) throw new InvalidOperationException("was: " + error);
    }

    [Given("an order is paid")]
    public async Task Pay()
    {
        await Task.Delay(100);
        Rule.Set(new PaidOrder("paid"));
        Journal.Write(Title, "paid");
    }

    [Then("the rule {string} was opened once")]
    public void RuleOpened(string title)
    {
        Hooks.Same(title, Rule.Get<string>("title"));
        Hooks.Same(1, Journal.Count(Title, "opened " + title));
    }

    [Then("the order was paid once")]
    public void PaidOnce()
    {
        Hooks.Same("paid", Rule.Get<PaidOrder>().Number);
        Hooks.Same(1, Journal.Count(Title, "paid"));
    }

    [Then("the rule knows {int} items of its feature")]
    public void RuleReadsFeature(int items) => Hooks.Same(items, Rule.Feature.Get<Warehouse>().Items);

    [Then("the rule context has no order")]
    public void NoOrder() => Hooks.Same(false, Rule.TryGet<PaidOrder>(out _));

    [Then("the hook for {string} did not run for {string}")]
    public void Filtered(string tag, string title)
    {
        Hooks.Same(title, Rule.RuleInfo.Title);
        Hooks.Same(false, Rule.TryGet<bool>(tag, out _));
    }

    [Given("stock {word} is filled")]
    public async Task FillStock(string name)
    {
        await Task.Delay(150);
        feature.Set(name, name);
        Journal.Write(Title, name);
    }

    [Then("stocks A and B were filled once")]
    public void StocksFilled()
    {
        Hooks.Same("A", feature.Get<string>("A"));
        Hooks.Same("B", feature.Get<string>("B"));
        Hooks.Same("A,B", string.Join(",", Journal.Of(Title).OrderBy(e => e)));
    }

    [Given("the till is opened")]
    public void OpenTill() => _till = true;

    [Then("the till was opened in this scenario")]
    public void TillOpened() => Hooks.Same(true, _till);

    private static Exception? Refused(Action write)
    {
        try
        {
            write();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }
}
