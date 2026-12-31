using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace ReportPortalNUnitTests;

/// <summary>Stands in for the ReportPortal server: accepts every request of the agent and keeps the logs it sends.</summary>
internal static class ReportPortalStub
{
    private static readonly ConcurrentQueue<string> Logs = [];

    // A module initializer, because the agent starts its launch in the first [BeforeTestRun] hook.
    [ModuleInitializer]
    internal static void Start()
    {
        var url = $"http://127.0.0.1:{FreePort()}/";
        var listener = new HttpListener();
        listener.Prefixes.Add(url);
        listener.Start();
        Environment.SetEnvironmentVariable("ReportPortal_Server_Url", url);
        _ = Task.Run(() => AnswerAsync(listener));
    }

    /// <summary>Waits for the text: the agent sends in the background.</summary>
    public static async Task<bool> HasLogAsync(string text)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (Logs.Any(log => log.Contains(text, StringComparison.Ordinal))) return true;
            await Task.Delay(100);
        }

        return false;
    }

    public static string AllLogs => string.Join(Environment.NewLine, Logs);

    private static async Task AnswerAsync(HttpListener listener)
    {
        while (true)
        {
            var context = await listener.GetContextAsync();
            using (var reader = new StreamReader(context.Request.InputStream))
            {
                var body = await reader.ReadToEndAsync();
                if (context.Request.Url!.AbsolutePath.Contains("/log", StringComparison.Ordinal)) Logs.Enqueue(body);
            }

            context.Response.ContentType = "application/json";
            await using var writer = new StreamWriter(context.Response.OutputStream);
            await writer.WriteAsync($$"""{ "id": "{{Guid.NewGuid()}}", "number": 1, "message": "ok", "responses": [] }""");
        }
    }

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
