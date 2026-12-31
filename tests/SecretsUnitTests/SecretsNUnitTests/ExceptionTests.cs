using NUnit.Framework;
using Ohirok.Secrets;

namespace SecretsNUnitTests;

[TestFixture]
public class ExceptionTests
{
    private const string Secret = "tok-0123456789";

    [SetUp]
    public void Hide()
    {
        TestSecrets.Clear();
        TestSecrets.Hide(Secret);
    }

    /// <summary>Fails when a version of .NET no longer keeps the message where <see cref="ExceptionMask"/> looks for it.</summary>
    [Test]
    public void The_Message_Is_Masked_And_The_Stack_Trace_Stays()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => throw new InvalidOperationException($"no user with {Secret}"))!;
        var stackTrace = exception.StackTrace;

        ExceptionMask.Apply(exception);

        Assert.That(exception.Message, Is.EqualTo("no user with ***"));
        Assert.That(exception.StackTrace, Is.EqualTo(stackTrace));
    }

    [Test]
    public void Exceptions_Inside_Are_Masked()
    {
        var exception = new InvalidOperationException("outer", new AggregateException($"several {Secret}",
            new ArgumentException($"first {Secret}"), new FormatException("second", new TimeoutException($"third {Secret}"))));

        ExceptionMask.Apply(exception);

        Assert.That(exception.ToString(), Does.Contain("several ***").And.Contain("first ***").And.Contain("third ***").And.Not.Contain(Secret));
    }

    [Test]
    public void A_Type_That_Builds_Its_Text_Itself_Is_Named_Once()
    {
        var console = Console.Out;
        using var written = new StringWriter();
        Console.SetOut(written);
        try
        {
            ExceptionMask.Apply(new OwnTextException());
            ExceptionMask.Apply(new OwnTextException());
        }
        finally
        {
            Console.SetOut(console);
        }

        Assert.That(written.ToString().Split(nameof(OwnTextException)), Has.Length.EqualTo(2));
        Assert.That(written.ToString(), Does.Not.Contain(Secret));
    }

    private sealed class OwnTextException : Exception
    {
        public override string Message => $"no user with {Secret}";
    }
}
