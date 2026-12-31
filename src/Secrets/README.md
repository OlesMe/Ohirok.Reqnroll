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

A value is also found as it is written in JSON, in a URL or a form, and in HTML.

`TestSecrets.MaskIn(text)` does the same for text that goes elsewhere, such as the log of your application.

## What is not hidden

- **The error the test runner reports itself.** The runner takes the message from the exception, which keeps its type and text
  for Retry, XFail and your hooks. So an exception with a secret in its message shows it in the console and in the TRX file.
  Mask the message where you throw it: `throw new LoginException(TestSecrets.MaskIn(response))`.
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
