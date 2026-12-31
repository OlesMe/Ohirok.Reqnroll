using Jint;
using NUnit.Framework;

namespace ReportingHistoryFileSystemNUnitTests
{
    /// <summary>The rules of report.js for what failed scenarios have in common and for what became slower, run as they are
    /// in the script.</summary>
    [TestFixture]
    public class ReportInsightsTests
    {
        private Engine _js = null!;

        [SetUp]
        public void LoadRules()
        {
            // The readable source: a Release build embeds the script minified.
            var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "report.js"));

            _js = new Engine();
            _js.Execute(Part(script, "var COMMON_MIN_FAILED", "function failureTraits("));
            _js.Execute(Part(script, "var SLOWER_MIN_RUNS", "function stepsDuration("));
            _js.Execute("""
                function scenarios(count, failed, prefix, trait, sameOutline) {
                    var list = [];
                    for (var i = 0; i < count; i++)
                        list.push({ id: prefix + i, failed: i < failed, definition: sameOutline ? prefix : prefix + i, traits: trait ? [trait] : [] });
                    return list;
                }
                function tag(label) { return { kind: 'tag', label: label }; }
                function value(column, v) { return { kind: 'value', label: column + ' = ' + v, column: column }; }
                function error(text) { return { kind: 'error', label: errorSignature(text) }; }
                function describe(found) { return found.map(function (c) { return c.labels.join('+') + ' ' + c.failed.length + '/' + c.total + ' rest ' + c.rest.failed + '/' + c.rest.total; }).join('; '); }
                """);
        }

        [TestCase("scenarios(4, 4, 'pay', tag('@pay')).concat(scenarios(16, 1, 'web', tag('@web')))", "@pay 4/4 rest 1/16", TestName = "A tag whose scenarios fail while the others pass")]
        [TestCase("scenarios(5, 4, 'pay', tag('@pay')).concat(scenarios(16, 0, 'web'))", "@pay 4/5 rest 0/16", TestName = "One passed scenario of five does not hide the tag")]
        [TestCase("scenarios(4, 3, 'pay', tag('@pay')).concat(scenarios(16, 0, 'web'))", "", TestName = "One passed scenario of four does")]
        [TestCase("scenarios(2, 2, 'pay', tag('@pay')).concat(scenarios(16, 0, 'web'))", "", TestName = "Two scenarios are too few")]
        [TestCase("scenarios(4, 4, 'pay', tag('@pay')).concat(scenarios(4, 3, 'web'))", "", TestName = "Nothing is named when the others fail as often")]
        [TestCase("scenarios(4, 4, 'pay', tag('@all'))", "", TestName = "Nothing is named when there are no others")]
        [TestCase("scenarios(4, 4, 'outline', tag('@pay'), true).concat(scenarios(16, 0, 'web'))", "", TestName = "The tag of a single outline is not named")]
        [TestCase("scenarios(4, 4, 'safari', value('browser', 'safari'), true).concat(scenarios(4, 0, 'edge', value('browser', 'edge'), true), scenarios(9, 9, 'other'))", "browser = safari 4/4 rest 0/4", TestName = "A value is compared with the other values of its column")]
        [TestCase("scenarios(3, 3, 'a', error('Timeout 30 ms')).concat(scenarios(3, 3, 'b', error('Timeout 4000 ms')))", "Timeout … ms 6/6 rest 0/0", TestName = "The same error with other numbers")]
        public void InCommon(string scenarios, string expected)
            => Assert.That(_js.Evaluate($"describe(findCommonFailures({scenarios}))").AsString(), Is.EqualTo(expected));

        [Test]
        public void Traits_Of_The_Same_Scenarios_Are_One_Line()
        {
            var found = _js.Evaluate("""
                var both = scenarios(3, 3, 'pay', tag('@pay'));
                both.forEach(function (s) { s.traits.push(tag('Area: payments')); });
                describe(findCommonFailures(both.concat(scenarios(6, 0, 'web'))))
                """).AsString();
            Assert.That(found, Is.EqualTo("@pay+Area: payments 3/3 rest 0/6"));
        }

        [TestCase("4000, [1000, 1100, 900]", true, TestName = "Four times the usual time")]
        [TestCase("4000, [1000, 1100]", false, TestName = "Two earlier runs are too few")]
        [TestCase("900, [100, 100, 100]", false, TestName = "Less than a second more")]
        [TestCase("4000, [1000, 1100, 3500]", false, TestName = "It was nearly as slow once before")]
        [TestCase("5000, [3000, 3100, 2900]", false, TestName = "Less than twice the usual time")]
        public void Slower(string arguments, bool expected)
            => Assert.That(_js.Evaluate($"findSlowdown({arguments}) !== null").AsBoolean(), Is.EqualTo(expected));

        private static string Part(string script, string from, string to)
        {
            var start = script.IndexOf(from, StringComparison.Ordinal);
            var end = script.IndexOf(to, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThan(0).And.LessThan(end), $"report.js no longer has '{from}' before '{to}'.");
            return script[start..end];
        }
    }
}
