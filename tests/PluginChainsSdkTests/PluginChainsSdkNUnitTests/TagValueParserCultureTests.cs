using System.Globalization;
using NUnit.Framework;
using Ohirok.PluginChains.Common;

namespace PluginChainsSdkNUnitTests
{
    public class TagValueParserCultureTests
    {
        [TestCase("en-US")]
        [TestCase("uk-UA")]
        [TestCase("de-DE")]
        public void A_time_is_read_the_same_on_every_machine(string culture)
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try
            {
                Assert.That(TagValueParser.TryParseTimeSpan("timeout:1.5s", ["timeout"], out var value), Is.True);
                Assert.That(value, Is.EqualTo(TimeSpan.FromSeconds(1.5)));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }
    }
}
