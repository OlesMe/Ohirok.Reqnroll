using System.Net;
using System.Text.Json;
using Ohirok.Secrets;
using Reqnroll;

namespace SecretsTests;

[Binding]
public sealed class Steps(IReqnrollOutputHelper output)
{
    private static string _password = "";

    [BeforeTestRun]
    public static void ReadSettings()
    {
        _password = TestSecrets.Hide("Kav&un 7%\"x");
        TestSecrets.Hide("tok-0123456789abcdefghijklmnopqrstuvwxyz0123456789abcdefghijklmnopqrstuvwxyz0123456789abcdefghijklmnopqrstuvwxyz0123456789");
        TestSecrets.Hide("abc"); // Too short: stays, with a warning.
    }

    [Given("a user signs in with the password {string}")]
    public void SignIn(string password)
    {
        if (password != _password) throw new InvalidOperationException("the step got another value");
    }

    [Given("a user signs in with a long token {string}")]
    public void SignInWithToken(string token) => output.WriteLine($"{token.Length} characters");

    [Given("the output has the password as it is, in JSON, in a URL and in HTML")]
    public void Write()
    {
        output.WriteLine($"plain {_password} end");
        output.WriteLine("json " + JsonSerializer.Serialize(new { password = _password }) + " end");
        output.WriteLine($"url https://shop.test/?p={Uri.EscapeDataString(_password)} end");
        output.WriteLine($"form p={WebUtility.UrlEncode(_password)} end");
        output.WriteLine($"html <b>{WebUtility.HtmlEncode(_password)}</b> end");
        output.WriteLine("short abc end");
    }

    [Given("the settings:")]
    public void Settings(DataTable table) => SignIn(table.Rows[0]["value"]);

    [Given("a log with the password is attached")]
    public void Attach()
    {
        var path = Path.Combine(Path.GetTempPath(), $"secrets-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, $"signing in with {_password}");
        output.AddAttachment(path);
    }

    [Then("the sign-in fails with the password in the error")]
    public void FailWithPassword() => throw new InvalidOperationException($"no user with the password {_password}!");

    [Then("the sign-in fails")]
    public void Fail() => throw new InvalidOperationException("no such user");
}
