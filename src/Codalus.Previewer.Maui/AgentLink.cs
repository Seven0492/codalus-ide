using System.Net.Sockets;
using System.Text;
using Avalonia.Threading;

namespace Codalus.Previewer.Maui;

/// <summary>
/// The previewer agent's protocol (ADR 0048), the IDE's side being <c>PreviewerSession</c>: connect back to the IDE's
/// loopback port, say <c>hello token</c>, then answer tab-separated request lines <c>id command args…</c> with
/// <c>id ok payload</c> or <c>id error message</c>. The WPF previewer's, on Avalonia's dispatcher.
/// </summary>
internal static class AgentLink
{
    private static readonly TimeSpan s_uiTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Serves requests until the IDE closes the connection (on the calling thread; never throws).</summary>
    public static void Serve(int port, string token, Func<string[], string> handle)
    {
        try
        {
            using var client = new TcpClient();
            client.Connect("127.0.0.1", port);
            client.NoDelay = true;
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, new UTF8Encoding(false));
            using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            writer.WriteLine("hello\t" + token);
            while (reader.ReadLine() is { } line)
            {
                var parts = line.Split('\t');
                if (parts.Length < 2)
                {
                    continue;
                }

                string reply;
                try
                {
                    reply = "ok\t" + handle(parts);
                }
                catch (Exception ex)
                {
                    reply = "error\t" + MauiTree.Clean((ex.InnerException ?? ex).Message);
                }

                writer.WriteLine(parts[0] + "\t" + reply);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            // The IDE went away or never listened: the preview goes on without selection.
            Console.Error.WriteLine("[maui previewer] agent: " + ex.Message);
        }
    }

    /// <summary>Runs <paramref name="work"/> on Avalonia's UI thread and waits for it (at most 10 s).</summary>
    public static string OnUiThread(Func<string> work)
    {
        var operation = Dispatcher.UIThread.InvokeAsync(work, DispatcherPriority.Send);
        if (!operation.GetTask().Wait(s_uiTimeout))
        {
            throw new TimeoutException("The previewer's UI thread didn't answer within 10 s.");
        }

        return operation.GetTask().Result;
    }
}
