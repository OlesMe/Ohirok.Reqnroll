# Ohirok.Secrets.ReqnrollPlugin

Keeps passwords and tokens out of test results: a registered value is replaced with `***`.

```bash
dotnet add package Ohirok.Secrets.ReqnrollPlugin
```

Register a value where it is read, in any code that runs before the value is used:

```csharp
[Binding]
public static class Settings
{
    public static string Password { get; private set; } = "";

    [BeforeTestRun]
    public static void Read() => Password = TestSecrets.Hide(Environment.GetEnvironmentVariable("SHOP_PASSWORD")!);
}
```

`TestSecrets.Hide` returns the value. It hides it for the rest of the run, in all tests; what was written earlier stays as it is.

## What is hidden

| Where | What |
| --- | --- |
| Cucumber messages, Reqnroll's HTML report, the Ohirok report and its history | step texts, tables, errors with stack traces, output, text attachments (`text/*`, JSON, XML, YAML) |
| Output of the test runner | what Reqnroll writes there: step texts, arguments, errors, output |
| The error the test runner reports, in the console and in the TRX file | the message of the exception and of the ones inside it |

A value is also found as it is written in JSON, in a URL or a form, and in HTML.

The message of an exception is changed in the exception itself, at the very end of the scenario or hook: its type and stack
trace stay, and Retry, XFail and your hooks see the message as it was thrown.

`TestSecrets.MaskIn(text)` does the same for text that goes elsewhere, such as the log of your application.

## What is not hidden

- **An exception that builds its text itself**, not from the message given to `Exception`. A warning in the output names its type.
  Mask the text where you throw it: `throw new LoginException(TestSecrets.MaskIn(response))`.
- An error that does not come from a step or a hook, for example a time limit of the test runner.
- Images, archives and other binary attachments.
- The attached files themselves: the copy in the messages and reports is masked, the file on the disk is not, and some test
  runners add that file to their results.
- `Console.WriteLine` and loggers that do not write through `IReqnrollOutputHelper`.
- Reporters that take steps and errors from Reqnroll's events and not from the messages. They get masked output only.
- Values changed in another way, for example Base64 of `user:password`. Register that value too.

## Settings

```json
{
  "secrets": {
    "minLength": 6
  }
}
```

A value shorter than `minLength` is not hidden, and a warning says so: a short value would also be found in ordinary words.
