using System.Diagnostics;
using System.Text.Json;
using Coast;

// Every launch, including a restart, binds to a private ephemeral port.
// Never accept an external address or a production data directory.
internal sealed class TestServer : IDisposable
{
    readonly Process process;
    readonly HttpClient http = new(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5) };
    readonly List<SurvivalLan> clients = new();
    public Uri Endpoint { get; }

    public TestServer(string dll, string directory)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            WorkingDirectory = directory
        };
        info.Environment["SURVIVAL_DATA"] = directory;
        info.Environment["DOTNET_ENVIRONMENT"] = "Production";
        info.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        info.ArgumentList.Add(dll);
        info.ArgumentList.Add("--urls");
        info.ArgumentList.Add("http://127.0.0.1:0");
        info.ArgumentList.Add("--Logging:LogLevel:Default=Warning");
        info.ArgumentList.Add("--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information");
        var ready = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, line) =>
        {
            string text = line.Data?.Trim();
            const string prefix = "Now listening on: ";
            if (text?.StartsWith(prefix, StringComparison.Ordinal) == true &&
                Uri.TryCreate(text[prefix.Length..], UriKind.Absolute, out var url) &&
                url.Host == "127.0.0.1" && url.Port > 0)
                ready.TrySetResult(url);
        };
        process.Exited += (_, _) => ready.TrySetException(new IOException("Test service exited during startup."));
        process.Start();
        try
        {
            process.BeginOutputReadLine();
            http.BaseAddress = ready.Task.WaitAsync(TimeSpan.FromSeconds(25)).GetAwaiter().GetResult();
            Endpoint = new Uri($"ws://127.0.0.1:{http.BaseAddress.Port}/play");
            WaitForEmpty();
        }
        catch { Dispose(); throw; }
    }

    public SurvivalLan Join(byte[] token, bool social = false, bool session = false)
    {
        var client = SurvivalLan.JoinOnline(Endpoint, token, social, session);
        clients.Add(client);
        return client;
    }

    public void Wait(Func<bool> done, string step, int seconds = 8)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            foreach (var c in clients) c.Pump();
            if (done()) return;
            if (process.HasExited || watch.Elapsed.TotalSeconds > seconds)
            {
                string states = string.Join(", ", clients.Select(c =>
                    c.Closed ? c.Error ?? "closed" : c.Match == null ? $"queue {c.WaitSeconds}" : $"P{c.Team} tick {c.Match.Ticks}"));
                throw new InvalidOperationException($"Timed out during {step} ({states})");
            }
            Thread.Sleep(15);
        }
    }

    public void WaitForEmpty()
    {
        Wait(() =>
        {
            using var json = JsonDocument.Parse(http.GetStringAsync("health").GetAwaiter().GetResult());
            var state = json.RootElement;
            return state.GetProperty("version").GetInt32() == RankWire.Version &&
                   state.GetProperty("waiting").GetInt32() == 0 && state.GetProperty("matches").GetInt32() == 0;
        }, "empty server");
    }

    public void Dispose()
    {
        foreach (var client in clients) client.Dispose();
        http.Dispose();
        if (!process.HasExited) process.Kill();
        process.WaitForExit();
        process.Dispose();
    }
}
