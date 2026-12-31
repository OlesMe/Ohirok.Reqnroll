using System.CodeDom;
using Gherkin.Ast;
using Ohirok.GenerationInterceptor.Infrastructure;
using Reqnroll.Generator;
using Reqnroll.Parser;

namespace Ohirok.GenerationInterceptor.Contexts;

public readonly struct StepContext(
TestClassGenerationContext genCtx,
List<CodeStatement> statements,
Step step,
int index,
int total)
{
    public TestClassGenerationContext GenCtx { get; } = genCtx;
    public List<CodeStatement> Statements { get; } = statements;
    public Step Step { get; } = step;
    public int Index { get; } = index;
    public int Total { get; } = total;
    public bool IsFirst => Index == 0;
    public bool IsLast => Index == Total - 1;
    public ReqnrollFeature Feature => GenCtx.Feature;
    public int Line => Step.Location.Line;
    public string Keyword => Step.Keyword.Trim();
    public string Text => Step.Text;
    public StepArgument? Argument => Step.Argument;

    public string[] Hashtags => HashtagCache.GetForStep(GenCtx, Line);
    public bool HasHashtags => Hashtags.Length > 0;

    public void Add(CodeStatement s) => Statements.Add(s);
    public void Add(string code) => Statements.Add(new CodeSnippetStatement(code));
}
