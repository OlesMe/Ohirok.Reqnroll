using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ohirok.PluginChains.Common;

namespace Ohirok.Secrets;

/// <summary>The values that must not appear in test results.</summary>
public static class TestSecrets
{
    internal const string Mask = "***";

    private static readonly object Gate = new();
    private static readonly HashSet<string> Known = [];

    // What is looked for, the longest first: a secret that contains another one is replaced as a whole.
    private static string[] _forms = [];

    /// <summary>Hides a value, from now on and in every test, as it is and as it is written in JSON, a URL and HTML.</summary>
    /// <returns>The value, so that the call fits where it is read:
    /// <c>var password = TestSecrets.Hide(configuration["password"]);</c></returns>
    /// <remarks>A value shorter than <c>secrets.minLength</c> is not hidden, with a warning in the output: it would also
    /// replace parts of ordinary words.</remarks>
    public static string Hide(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));

        var minLength = SecretsConfig.Section.MinLength;
        if (value.Trim().Length < minLength)
        {
            Console.WriteLine($"[SECRETS] warning: a value of {value.Length} characters is not hidden, the shortest is {minLength}.");
            return value;
        }

        lock (Gate)
        {
            if (Known.Add(value))
                _forms = [.. _forms.Concat(FormsOf(value)).Distinct().OrderByDescending(f => f.Length)];
        }
        return value;
    }

    /// <summary>The text with every hidden value replaced with <c>***</c>, for output that does not go through Reqnroll.</summary>
    public static string MaskIn(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        foreach (var form in Volatile.Read(ref _forms))
            text = text.Replace(form, Mask);
        return text;
    }

    internal static bool Any => Volatile.Read(ref _forms).Length > 0;

    internal static void Clear()
    {
        lock (Gate)
        {
            Known.Clear();
            _forms = [];
        }
    }

    private static IEnumerable<string> FormsOf(string value)
    {
        yield return value;
        yield return Json(value, JavaScriptEncoder.Default);
        yield return Json(value, JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
        yield return WebUtility.HtmlEncode(value);
        yield return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        foreach (var url in new[] { Uri.EscapeDataString(value), WebUtility.UrlEncode(value) })
        {
            yield return url;
            yield return LowerHex(url);
        }
    }

    private static string Json(string value, JavaScriptEncoder encoder)
        => JsonEncodedText.Encode(value, encoder).ToString();

    // %2B and %2b are the same character.
    private static string LowerHex(string url)
        => Regex.Replace(url, "%[0-9A-F]{2}", hex => hex.Value.ToLowerInvariant(), RegexOptions.None, TimeSpan.FromSeconds(1));
}
