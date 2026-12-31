using Ohirok.Retry.Attributes;
using Ohirok.Retry.Core;
using Ohirok.XFail.ReqnrollPlugin;
using Ohirok.XFail.ReqnrollPlugin.Attributes;
using Reqnroll;

namespace ReportPortalNUnitTests;

[Binding]
public class HookProbe
{
    public static readonly List<string> Fired = [];

    [OnRetry]
    public void Retried(RetryContext retry) { lock (Fired) Fired.Add("OnRetry"); }

    [OnXFail]
    public void ExpectedFailure(XFailScenarioContext xfail) { lock (Fired) Fired.Add("OnXFail"); }
}
