using System.Collections.Concurrent;
using System.Reflection;

namespace Ohirok.Secrets;

/// <summary>Replaces the hidden values in the message of an exception, in place: the runner has to get the same object, whose
/// type and stack trace tell it what happened.</summary>
internal static class ExceptionMask
{
    // .NET offers no other way to change a message. Where the field is missing, the warning below says that nothing was hidden.
    private static readonly FieldInfo? Message = typeof(Exception).GetField("_message", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly ConcurrentDictionary<Type, bool> Warned = new();

    public static void Apply(Exception exception)
    {
        if (!TestSecrets.Any) return;

        MaskMessages(exception);

        var text = exception.ToString();
        if (TestSecrets.MaskIn(text) != text && Warned.TryAdd(exception.GetType(), true))
            Console.WriteLine($"[SECRETS] warning: the text of {exception.GetType().FullName} has a value that could not be hidden, "
                + "because the exception builds the text itself. Mask it where the exception is thrown: TestSecrets.MaskIn(text).");
    }

    private static void MaskMessages(Exception exception)
    {
        if (Message?.GetValue(exception) is string message && TestSecrets.MaskIn(message) is var masked && masked != message)
            Message.SetValue(exception, masked);

        if (exception is AggregateException aggregate)
        {
            foreach (var inner in aggregate.InnerExceptions)
                MaskMessages(inner);
        }
        else if (exception.InnerException is { } inner)
        {
            MaskMessages(inner);
        }
    }
}
