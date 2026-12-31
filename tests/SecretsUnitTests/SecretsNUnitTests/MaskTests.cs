using System.Text;
using Io.Cucumber.Messages.Types;
using NUnit.Framework;
using Ohirok.Secrets;
using Reqnroll.Formatters.PayloadProcessing;

namespace SecretsNUnitTests;

[TestFixture]
public class MaskTests
{
    [SetUp]
    public void Forget() => TestSecrets.Clear();

    [TestCase("p&ss\"wörd +1", "a p&ss\"wörd +1 b", TestName = "As it is")]
    [TestCase("p&ss\"wörd +1", "a p\\u0026ss\\u0022w\\u00F6rd \\u002B1 b", TestName = "In JSON with everything escaped")]
    [TestCase("p&ss\"wörd +1", "a p&ss\\\"wörd +1 b", TestName = "In JSON with only the quotes escaped")]
    [TestCase("p&ss\"wörd +1", "a p%26ss%22w%C3%B6rd%20%2B1 b", TestName = "In a URL")]
    [TestCase("p&ss\"wörd +1", "a p%26ss%22w%c3%b6rd+%2b1 b", TestName = "In a form, with lower-case codes")]
    [TestCase("p&ss\"wörd +1", "a p&amp;ss&quot;w&#246;rd +1 b", TestName = "In HTML")]
    [TestCase("line one\nline two", "a line one\\nline two b", TestName = "Several lines in JSON")]
    public void Written(string secret, string text)
    {
        TestSecrets.Hide(secret);
        Assert.That(TestSecrets.MaskIn(text), Is.EqualTo("a *** b"));
    }

    [Test]
    public void A_Secret_Inside_A_Longer_One_Leaves_No_Rest()
    {
        TestSecrets.Hide("secret");
        TestSecrets.Hide("secret-and-more");
        Assert.That(TestSecrets.MaskIn("a secret-and-more b secret"), Is.EqualTo("a *** b ***"));
    }

    [TestCase("")]
    [TestCase("12345")]
    [TestCase("  123  ")]
    public void A_Short_Value_Is_Not_Hidden(string value)
    {
        Assert.That(TestSecrets.Hide(value), Is.EqualTo(value));
        Assert.That(TestSecrets.Any, Is.False);
    }

    [Test]
    public void A_Message_Without_Secrets_Is_The_Same_Object()
    {
        TestSecrets.Hide("another value");
        var message = Output("nothing to hide");
        Assert.That(MessageMask.Apply(message), Is.SameAs(message));
    }

    [Test]
    public void A_Secret_Of_Digits_Changes_Texts_And_No_Numbers()
    {
        TestSecrets.Hide("123456789");
        var masked = MessageMask.Apply(Envelope.Create(new TestStepFinished("case", "step",
            new TestStepResult(new Duration(1, 123456789), "code 123456789", TestStepResultStatus.FAILED, null),
            new Timestamp(5, 123456789))));

        var result = masked.TestStepFinished.TestStepResult;
        Assert.That(result.Message, Is.EqualTo("code ***"));
        Assert.That(result.Duration.Nanos, Is.EqualTo(123456789));
        Assert.That(result.Status, Is.EqualTo(TestStepResultStatus.FAILED));
        Assert.That(masked.TestStepFinished.Timestamp.Nanos, Is.EqualTo(123456789));
    }

    [Test]
    public void References_And_Enumerations_Stay()
    {
        TestSecrets.Hide("PASSED");
        TestSecrets.Hide("step-1");
        var message = MessageMask.Apply(Envelope.Create(new TestStepFinished("case", "step-1",
            new TestStepResult(new Duration(0, 0), "PASSED step-1", TestStepResultStatus.PASSED, null), new Timestamp(0, 0))));

        Assert.That(message.TestStepFinished.TestStepId, Is.EqualTo("step-1"));
        Assert.That(message.TestStepFinished.TestStepResult.Status, Is.EqualTo(TestStepResultStatus.PASSED));
        Assert.That(message.TestStepFinished.TestStepResult.Message, Is.EqualTo("*** ***"));
    }

    [TestCase("text/plain", true)]
    [TestCase("application/json; charset=utf-8", true)]
    [TestCase("image/svg+xml", true)]
    [TestCase("image/png", false)]
    public void An_Encoded_Attachment_Is_Masked_When_It_Is_Text(string mediaType, bool expected)
    {
        TestSecrets.Hide("the password");
        var body = Convert.ToBase64String(Encoding.UTF8.GetBytes("з the password"));
        var message = NdjsonSerializer.Deserialize(
            $$$"""{"attachment":{"body":"{{{body}}}","contentEncoding":"BASE64","mediaType":"{{{mediaType}}}"}}""");

        var content = Encoding.UTF8.GetString(Convert.FromBase64String(MessageMask.Apply(message).Attachment.Body));
        Assert.That(content, Is.EqualTo(expected ? "з ***" : "з the password"));
    }

    private static Envelope Output(string text) => NdjsonSerializer.Deserialize(
        $$$"""{"attachment":{"body":"{{{text}}}","contentEncoding":"IDENTITY","mediaType":"text/x.cucumber.log+plain"}}""");
}
