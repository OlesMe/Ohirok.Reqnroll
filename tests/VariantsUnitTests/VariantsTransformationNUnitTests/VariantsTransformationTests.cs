using System.Globalization;
using Gherkin.Ast;
using NUnit.Framework;
using Ohirok.Variants;
using Reqnroll.Parser;

namespace VariantsTransformationNUnitTests;

/// <summary>
/// What the runner suites cannot show: inputs that fail generation, and inputs that must come back untouched.
/// The expansion itself is tested end to end in tests/VariantsTests on every runner.
/// </summary>
public class VariantsTransformationTests
{
    static ReqnrollDocument Parse(string feature)
        => new ReqnrollGherkinParser(new CultureInfo("en-US"))
            .Parse(new StringReader(feature), new ReqnrollDocumentLocation("Sample.feature"));

    [Test]
    public void Without_configured_keys_the_document_is_returned_as_is()
    {
        var document = Parse("Feature: F\n@Browser:Chrome\nScenario: S\n  Given a step\n");

        Assert.That(new VariantsTransformation([]).Transform(document), Is.SameAs(document));
    }

    [Test]
    public void Without_variant_tags_the_document_is_returned_as_is()
    {
        var document = Parse("Feature: F\n@issue:12\nScenario: S\n  Given a step\n");

        Assert.That(new VariantsTransformation(["Browser"]).Transform(document), Is.SameAs(document));
    }

    [Test]
    public void A_variant_tag_without_a_value_fails_with_its_location()
    {
        var document = Parse("Feature: F\n\n@Browser:\nScenario: S\n  Given a step\n");

        var ex = Assert.Throws<SemanticParserException>(() => new VariantsTransformation(["Browser"]).Transform(document));
        Assert.Multiple(() =>
        {
            Assert.That(ex!.Message, Does.Contain("@Browser:"));
            Assert.That(ex.Location?.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void An_outline_repeats_each_examples_block_per_value_with_the_column_added()
    {
        var document = Parse("Feature: F\n@Browser:Chrome @Browser:Firefox\nScenario Outline: S\n  Given a step <n>\n\n  @rows\n  Examples: Rows\n    | n |\n    | 1 |\n    | 2 |\n");

        var outline = (Scenario)new VariantsTransformation(["Browser"]).Transform(document).ReqnrollFeature.Children.Single();
        var chrome = outline.Examples.First();

        Assert.Multiple(() =>
        {
            Assert.That(outline.Tags, Is.Empty, "the variant tags are consumed");
            Assert.That(outline.Examples.Select(e => e.Name), Is.EqualTo(new[] { "Rows (Browser: Chrome)", "Rows (Browser: Firefox)" }));
            Assert.That(chrome.Tags.Select(t => t.Name), Is.EqualTo(new[] { "@rows", "@Browser:Chrome" }));
            Assert.That(chrome.TableHeader.Cells.Select(c => c.Value), Is.EqualTo(new[] { "n", "Browser" }));
            Assert.That(chrome.TableBody.Select(r => string.Join(",", r.Cells.Select(c => c.Value))), Is.EqualTo(new[] { "1,Chrome", "2,Chrome" }));
        });
    }

    [Test]
    public void Scenario_becomes_an_outline_with_one_examples_block_per_value()
    {
        var document = Parse("Feature: F\n@smoke @Browser:Chrome @Browser:Firefox\nScenario: S\n  Given a step\n");

        var scenario = new VariantsTransformation(["Browser"]).Transform(document).ReqnrollFeature.Children.Single();

        Assert.That(scenario, Is.InstanceOf<ScenarioOutline>());
        var outline = (ScenarioOutline)scenario;
        Assert.Multiple(() =>
        {
            Assert.That(outline.Tags.Select(t => t.Name), Is.EqualTo(new[] { "@smoke" }));
            Assert.That(outline.Examples.Select(e => e.Name), Is.EqualTo(new[] { "Browser: Chrome", "Browser: Firefox" }));
            Assert.That(outline.Examples.Select(e => e.Tags.Single().Name), Is.EqualTo(new[] { "@Browser:Chrome", "@Browser:Firefox" }));
            Assert.That(outline.Examples.Select(e => e.TableBody.Single().Cells.Single().Value), Is.EqualTo(new[] { "Chrome", "Firefox" }));
        });
    }

    // One line per generated test: the values of its row and the tags of its block.
    static string[] Tests(string feature, params string[] keys)
        => [.. new VariantsTransformation(keys).Transform(Parse(feature)).ReqnrollFeature.Children.OfType<Scenario>().Single().Examples
            .SelectMany(e => e.TableBody.Select(r =>
                $"{string.Join(",", r.Cells.Select(c => c.Value))} {string.Join(" ", e.Tags.Select(t => t.Name))}".TrimEnd()))];

    [Test]
    public void The_rows_of_a_table_of_variants_multiply_the_examples_and_the_tags()
    {
        var tests = Tests("""
            Feature: F
            @Browser:Chrome @Browser:Firefox
            Scenario Outline: S
              Given <n> on <Device> in <Locale>
              Examples:
                | n |
                | 1 |
              @variants @mobile
              Examples:
                | Device | Locale |
                | phone  | uk-UA  |
                | tablet | de-DE  |
            """, "Browser", "Device");

        Assert.That(tests, Is.EqualTo(new[]
        {
            "1,Chrome,phone,uk-UA @Browser:Chrome @mobile @Device:phone",
            "1,Chrome,tablet,de-DE @Browser:Chrome @mobile @Device:tablet",
            "1,Firefox,phone,uk-UA @Browser:Firefox @mobile @Device:phone",
            "1,Firefox,tablet,de-DE @Browser:Firefox @mobile @Device:tablet",
        }));
    }

    [Test]
    public void A_table_of_variants_needs_no_configured_key_and_no_other_examples()
        => Assert.That(Tests("Feature: F\nScenario Outline: S\n  Given <Role>\n  @variants\n  Examples:\n    | Role  |\n    | admin |\n    | guest |\n"),
            Is.EqualTo(new[] { "admin", "guest" }));

    [Test]
    public void A_table_of_variants_replaces_the_tags_of_the_same_key()
        => Assert.That(Tests("Feature: F\n@Browser:Chrome\nScenario Outline: S\n  Given <Browser>\n  @variants\n  Examples:\n    | Browser |\n    | Edge    |\n", "Browser"),
            Is.EqualTo(new[] { "Edge @Browser:Edge" }));

    const string WithExclusion = """
        Feature: F
        @Browser:Chrome @Browser:Safari @Device:phone @Device:tablet
        Scenario Outline: S
          Given <n>
          Examples:
            | n |
            | 1 |
            | 2 |
          @excluding
          Examples:
            | {0} |
            | {1} |
        """;

    static string Excluding(string columns, string values)
        => WithExclusion.Replace("{0}", columns).Replace("{1}", values);

    [Test]
    public void An_excluded_combination_is_left_out()
        => Assert.That(Tests(Excluding("Browser | Device", "Safari | tablet"), "Browser", "Device").Select(t => t.Split(' ')[0]),
            Is.EqualTo(new[] { "1,Chrome,phone", "2,Chrome,phone", "1,Chrome,tablet", "2,Chrome,tablet", "1,Safari,phone", "2,Safari,phone" }));

    [Test]
    public void An_exclusion_can_name_a_column_of_the_examples()
        => Assert.That(Tests(Excluding("n | Browser", "2 | Safari"), "Browser", "Device").Select(t => t.Split(' ')[0]),
            Is.EqualTo(new[] { "1,Chrome,phone", "2,Chrome,phone", "1,Chrome,tablet", "2,Chrome,tablet", "1,Safari,phone", "1,Safari,tablet" }));

    [TestCase("Brwser", "Safari", "Brwser")]
    [TestCase("Browser", "Safary", "Safary")]
    public void A_misspelt_exclusion_fails(string column, string value, string named)
    {
        var ex = Assert.Throws<SemanticParserException>(() => Tests(Excluding(column, value), "Browser", "Device"));
        Assert.That(ex!.Message, Does.Contain(named));
    }

    [TestCase("  @variants\n  Examples:\n    | n |\n    | 3 |\n", "both in the examples and in the table")]
    [TestCase("  @variants\n  Examples:\n    | a |\n    | 3 |\n  @variants\n  Examples:\n    | a |\n    | 4 |\n", "more than one table")]
    [TestCase("  @excluding\n  Examples:\n    | n |\n    | 1 |\n", "has no variants")]
    [TestCase("  @variants\n  Examples:\n    | a |\n    | 3 |\n  @excluding\n  Examples:\n    | a |\n    | 3 |\n", "leaves no combination")]
    public void Tables_that_contradict_fail(string tables, string message)
    {
        var ex = Assert.Throws<SemanticParserException>(() => Tests("Feature: F\nScenario Outline: S\n  Given <n>\n  Examples:\n    | n |\n    | 1 |\n" + tables));
        Assert.That(ex!.Message, Does.Contain(message));
    }

    [Test]
    public void Pairwise_is_inherited_and_the_same_every_time()
    {
        const string feature = """
            @pairwise @A:1 @A:2 @A:3 @B:1 @B:2 @B:3 @C:1 @C:2 @C:3 @D:1 @D:2 @D:3
            Feature: F
            Scenario: S
              Given a step
            """;
        var tests = Tests(feature, "A", "B", "C", "D");

        Assert.Multiple(() =>
        {
            Assert.That(tests, Has.Length.InRange(9, 14), "81 combinations, and 9 is the least that can cover the pairs");
            Assert.That(tests, Is.EqualTo(Tests(feature, "A", "B", "C", "D")));
        });
    }
}
