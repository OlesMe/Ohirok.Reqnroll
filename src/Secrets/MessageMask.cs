using System.Text;
using System.Text.Json.Nodes;
using Io.Cucumber.Messages.Types;
using Reqnroll.Formatters.PayloadProcessing;

namespace Ohirok.Secrets;

/// <summary>Replaces the hidden values in every text of a Cucumber message.</summary>
internal static class MessageMask
{
    public static Envelope Apply(Envelope message)
    {
        if (!TestSecrets.Any) return message;

        var root = JsonNode.Parse(NdjsonSerializer.Serialize(message))!;
        return MaskChildren(root) ? NdjsonSerializer.Deserialize(root.ToJsonString()) : message;
    }

    // Values only, never the text of the whole message: a secret of digits must not hit a number or a name in it.
    private static bool MaskChildren(JsonNode node)
    {
        var changed = false;
        if (node is JsonObject obj)
        {
            var encoded = IsEncodedText(obj);
            foreach (var name in obj.Select(p => p.Key).ToList())
            {
                if (IsStructure(name) || obj[name] is not { } child) continue;
                if (Masked(child, encoded && name == "body") is { } text)
                {
                    obj[name] = text;
                    changed = true;
                }
                else
                {
                    changed |= MaskChildren(child);
                }
            }
        }
        else if (node is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                if (array[i] is not { } child) continue;
                if (Masked(child, encoded: false) is { } text)
                {
                    array[i] = text;
                    changed = true;
                }
                else
                {
                    changed |= MaskChildren(child);
                }
            }
        }
        return changed;
    }

    // References between messages and values of enumerations: with a part replaced the message could not be read.
    private static bool IsStructure(string name)
        => name is "id" or "type" or "keywordType" or "status" or "mediaType" or "contentEncoding"
           || name.EndsWith("Id", StringComparison.Ordinal)
           || name.EndsWith("Ids", StringComparison.Ordinal);

    private static string? Masked(JsonNode node, bool encoded)
    {
        if (node is not JsonValue value || !value.TryGetValue<string>(out var text)) return null;
        if (!encoded)
        {
            var masked = TestSecrets.MaskIn(text);
            return masked == text ? null : masked;
        }

        var content = Encoding.UTF8.GetString(Convert.FromBase64String(text));
        var maskedContent = TestSecrets.MaskIn(content);
        return maskedContent == content ? null : Convert.ToBase64String(Encoding.UTF8.GetBytes(maskedContent));
    }

    /// <summary>A text file attached to a test: its content is in the message as Base64.</summary>
    private static bool IsEncodedText(JsonObject attachment)
    {
        if ((string?)attachment["contentEncoding"] != "BASE64" || attachment["mediaType"] is not { } node) return false;
        var type = ((string?)node ?? "").Split(';')[0].Trim().ToLowerInvariant();
        return type.StartsWith("text/", StringComparison.Ordinal)
               || type.EndsWith("json", StringComparison.Ordinal)
               || type.EndsWith("xml", StringComparison.Ordinal)
               || type is "application/javascript" or "application/x-www-form-urlencoded" or "application/yaml" or "application/x-yaml";
    }
}
