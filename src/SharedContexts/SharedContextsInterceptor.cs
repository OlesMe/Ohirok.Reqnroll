using System.CodeDom;
using Gherkin.Ast;
using Ohirok.GenerationInterceptor.Contexts;
using Ohirok.GenerationInterceptor.Core;
using Reqnroll.Generator;

namespace Ohirok.SharedContexts;

/// <summary>Wraps the teardown of the test class, the only code that runs after the feature's last scenario on any thread,
/// and marks the steps of a <c>#once</c> Background.</summary>
internal sealed class SharedContextsInterceptor : GenerationInterceptor.Core.GenerationInterceptor
{
    private const string OnceKey = "__ohirokBackgroundOnce__";

    // The mark stands right before the step, inside what other plugins put around it.
    public override int Order => 1_000_000;

    public override void AfterTestClass(in TestClassContext ctx)
    {
        var statements = ctx.GenCtx.TestClassCleanupMethod.Statements;
        statements.Insert(0, new CodeSnippetStatement("await Ohirok.SharedContexts.SharedLevels.EndFeatureAsync(featureInfo, async () =>\n{"));
        statements.Add(new CodeSnippetStatement("});"));

        foreach (var title in ctx.Feature.Children.OfType<Rule>().GroupBy(r => r.Name).Where(g => g.Count() > 1).Select(g => g.Key))
            ctx.GenCtx.GenerationWarnings.Add($"The feature \"{ctx.Feature.Name}\" has several rules named \"{title}\": they share one RuleContext and their hooks run once for all of them.");
    }

    public override void BeforeFeatureBackgroundSteps(in FeatureBackgroundStepsContext ctx)
        => Open(ctx.GenerationContext, ctx.Background, ofRule: false);

    public override void AfterFeatureBackgroundSteps(in FeatureBackgroundStepsContext ctx)
        => ctx.GenerationContext.CustomData.Remove(OnceKey);

    public override void BeforeRuleBackgroundSteps(in RuleBackgroundStepsContext ctx)
        => Open(ctx.GenerationContext, ctx.Background, ofRule: true);

    public override void AfterRuleBackgroundSteps(in RuleBackgroundStepsContext ctx)
        => ctx.GenerationContext.CustomData.Remove(OnceKey);

    public override void BeforeStep(in StepContext ctx)
    {
        if (ctx.GenCtx.CustomData.TryGetValue(OnceKey, out var ofRule))
            ctx.Add($"Ohirok.SharedContexts.BackgroundOnce.Next(testRunner, {((bool)ofRule ? "true" : "false")}, {ctx.Index});");
    }

    private static void Open(TestClassGenerationContext context, Background background, bool ofRule)
    {
        if (CommentHashtags.Above(context.Document, background.Location.Line)
                .Contains(SharedContextsConfig.Section.OnceHashtag, StringComparer.OrdinalIgnoreCase))
            context.CustomData[OnceKey] = ofRule;
    }
}
