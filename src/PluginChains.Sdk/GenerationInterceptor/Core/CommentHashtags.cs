using Ohirok.GenerationInterceptor.Infrastructure;
using Reqnroll.Parser;

namespace Ohirok.GenerationInterceptor.Core;

/// <summary>Hashtags of elements that Gherkin allows no tags on, such as a Background: written in the comment above it. The
/// hashtags of steps come from the step's own context.</summary>
public static class CommentHashtags
{
    /// <summary>The hashtags, without <c>#</c>, of the comment lines directly above a line.</summary>
    public static string[] Above(ReqnrollDocument document, int line)
    {
        var comments = (document.Comments ?? []).ToDictionary(c => c.Location.Line, c => c.Text);
        var hashtags = new List<string>();
        while (comments.TryGetValue(--line, out var text))
            hashtags.InsertRange(0, HashtagExtractor.Extract(text));
        return [.. hashtags];
    }
}
