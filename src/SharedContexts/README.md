# Ohirok.SharedContexts.ReqnrollPlugin

What the scenarios of a rule or a feature share, also when they run in parallel: hooks that run once, a context for each,
and a Background that runs once.

```bash
dotnet add package Ohirok.SharedContexts.ReqnrollPlugin
```

Reqnroll runs `[BeforeFeature]` once for each test thread that runs scenarios of the feature, and gives each thread a
`FeatureContext` of its own. It has no hooks and no context for a rule.

## Hooks

| Hook | Runs |
| --- | --- |
| `[BeforeFeatureOnce]` | once for the feature, before the first `[BeforeFeature]` |
| `[BeforeRule]` | once for the rule, before the `[BeforeScenario]` hooks of its first scenario |
| `[AfterRule]` | once for the rule, after all scenarios of the feature |
| `[AfterFeatureOnce]` | once for the feature, after the `[AfterFeature]` hooks of every thread |

The first scenario that needs a rule or a feature opens it; the others wait, on whatever thread they are. A rule none of whose
scenarios runs is not opened.

```csharp
[Binding]
public sealed class RefundHooks
{
    [BeforeRule("@refunds")]
    public async Task OpenShop(RuleContext rule) => rule.Set(await Shop.OpenAsync(rule.RuleInfo.Title));

    [AfterRule("@refunds")]
    public void Report(RuleContext rule) => Console.WriteLine(rule.Get<Shop>().Orders);
}
```

- The arguments of a hook are filters on tags: of the feature, and for a rule also its own. `Order` works as in Reqnroll.
- A hook may be static or not. Its class is not the one the scenarios use: it lives as long as the rule or the feature,
  and it can take what is registered for the whole run, the shared feature context and the rule context. There is no
  scenario, so no `ScenarioContext` and no `IReqnrollOutputHelper`.
- When an opening hook fails, every scenario of the rule or the feature fails with that error; the hook is not tried again.
- All closing hooks run, also after a failed one. Their errors fail the teardown of the test class, which each runner
  reports in its own way.

## Contexts

`SharedFeatureContext` and `RuleContext` come through the constructor of a binding class or as a parameter of a hook:

```csharp
[Binding]
public sealed class RefundSteps(RuleContext rule)
{
    [When("the order is returned")]
    public Task Return() => rule.Get<Shop>().ReturnAsync();
}
```

| Member | |
| --- | --- |
| `Set(value)`, `Set(value, "key")` | store a value under its type or a key |
| `Get<T>()`, `Get<T>("key")` | read it; an error when there is none |
| `TryGet(out T value)`, `TryGet("key", out T value)` | read it if there is one |
| `FeatureInfo`, `RuleInfo`, `RuleContext.Feature` | what the context belongs to |

**Values are written only while the rule or the feature opens**: in its opening hooks and in its `#once` Background. A
scenario that writes gets an error that names the right place. So scenarios do not depend on each other through the
context, in whatever order they run. Read-only is the context and not the objects in it: what scenarios are meant to change
together goes there as a thread-safe object.

Values that are `IDisposable` are disposed after the closing hooks, the last written first.

A scenario outside a rule has no `RuleContext`. A binding class used by such scenarios too takes `IObjectContainer` and
resolves the context where it is needed.

## A Background that runs once

```gherkin
# The warehouse is filled for all scenarios #once
Background:
  Given the warehouse is full
```

Gherkin allows no tag above a Background, so the hashtag stands in the comment directly above it. It works for the
Background of a feature and of a rule.

The first scenario runs the steps. In the others the steps stay where they are, wait for the result and do not call the step
methods; their output says in which scenario they ran. Reports and test results keep the same scenarios and steps.

```csharp
[Given("the warehouse is full")]
public async Task Fill() => feature.Set(await Warehouse.FillAsync());   // feature is a SharedFeatureContext
```

- What the other scenarios need goes into `SharedFeatureContext`, or into `RuleContext` for the Background of a rule.
  Values in `ScenarioContext` and in fields of the step class stay in the scenario that ran the steps, and what its
  container created is disposed at its end.
- Step hooks, such as `[BeforeStep]`, run in every scenario.
- When a step fails, every scenario fails on it with the same error. The others learn of it when the scenario that ran the
  steps is over, since a retry may still succeed. A retry of another scenario does not run the steps again.
- Steps marked `#retry` or `#parallel` work as elsewhere.

## Limits

- **The end of a rule is the end of its feature.** Which scenario of a rule is the last cannot be known: a filter, a retry and
  the order of tests hide it. Rules are closed together, the last opened first.
- **When a feature ends depends on the runner.** It is the teardown of the test class. MSTest before version 4 runs it at the
  end of the test assembly.
- **Rules with the same title in one feature count as one.** The build warns about them.
- **Separate processes share nothing.** Each opens the feature for itself.

## Configuration

```json
{
  "sharedContexts": { "onceHashtag": "once" }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `onceHashtag` | `once` | The hashtag above a Background that makes it run once. |
