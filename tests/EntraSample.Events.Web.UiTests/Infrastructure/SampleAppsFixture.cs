using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Playwright;

namespace EntraSample.Events.Web.UiTests.Infrastructure;

/// <summary>
/// Hosts the real thing: the API and the web application as separate processes over real HTTP —
/// exactly what the acceptance scenarios claim (research R10) — plus one Playwright browser.
/// Test ports (5101/5102) deliberately differ from the launch profile's (7001/7002) so the
/// suite never collides with a developer's running session. The API can be stopped and
/// restarted mid-suite for the unreachable-API edge case; restarting resets its in-memory data,
/// so tests create the programs they need through the UI rather than leaning on the seed.
/// </summary>
public sealed class SampleAppsFixture : IAsyncLifetime
{
    /// <summary>The API process's address for this suite.</summary>
    public const string ApiUrl = "http://localhost:5101";

    /// <summary>The web application's address for this suite.</summary>
    public const string WebUrl = "http://localhost:5102";

    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private readonly string _repoRoot = FindRepoRoot();
    private readonly StringBuilder _processOutput = new();

    private Process? _api;
    private Process? _web;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await StartApiAsync();

        _web = StartProject(
            "src/EntraSample.Events.Web",
            WebUrl,
            new Dictionary<string, string> { ["EventsApi__BaseUrl"] = ApiUrl });
        await WaitUntilUpAsync(WebUrl + "/");

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        Stop(_web);
        Stop(_api);
    }

    /// <summary>Starts (or restarts) the API process and waits until it answers.</summary>
    public async Task StartApiAsync()
    {
        _api = StartProject("src/EntraSample.Events.Api", ApiUrl, new Dictionary<string, string>());
        await WaitUntilUpAsync(ApiUrl + "/api/event-programs");
    }

    /// <summary>Stops the API process — the unreachable-API edge case (FR-115).</summary>
    public void StopApi()
    {
        Stop(_api);
        _api = null;
    }

    /// <summary>
    /// A fresh page in its own browser context (own cookies — effectively a private window).
    /// Core flows pass <paramref name="javaScriptEnabled"/> = false to prove FR-121.
    /// </summary>
    /// <param name="javaScriptEnabled">Whether the page may run the site's scripts.</param>
    public async Task<IPage> NewPageAsync(bool javaScriptEnabled = true)
    {
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = WebUrl,
            JavaScriptEnabled = javaScriptEnabled,
        });

        return await context.NewPageAsync();
    }

    private Process StartProject(string relativeProjectPath, string url, Dictionary<string, string> environment)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = _repoRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("--project");
        startInfo.ArgumentList.Add(Path.Combine(_repoRoot, relativeProjectPath));
        startInfo.ArgumentList.Add("--no-launch-profile");
        startInfo.EnvironmentVariables["ASPNETCORE_URLS"] = url;
        // UiTest (not Development): activates each process's test-only authentication bypass
        // (Program.cs, research.md R5 addendum) — no live Entra ID tenant is available here.
        startInfo.EnvironmentVariables["ASPNETCORE_ENVIRONMENT"] = "UiTest";
        foreach (var (key, value) in environment)
        {
            startInfo.EnvironmentVariables[key] = value;
        }

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {relativeProjectPath}.");

        // Drain the pipes: a full pipe would block the child; the text feeds startup failures.
        process.OutputDataReceived += (_, e) => AppendOutput(relativeProjectPath, e.Data);
        process.ErrorDataReceived += (_, e) => AppendOutput(relativeProjectPath, e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        return process;
    }

    private void AppendOutput(string source, string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_processOutput)
        {
            _processOutput.AppendLine($"[{source}] {line}");
        }
    }

    private async Task WaitUntilUpAsync(string url)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow + StartupTimeout;

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var response = await http.GetAsync(url);
                // Pre-existing gap from Phase 3a: every API endpoint now requires a token, so
                // the liveness probe against a real endpoint can never see 2xx. A 401 still
                // proves the process is up and answering HTTP, which is all this check needs.
                if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            await Task.Delay(500);
        }

        string output;
        lock (_processOutput)
        {
            output = _processOutput.ToString();
        }

        throw new TimeoutException($"{url} did not come up within {StartupTimeout}. Process output:\n{output}");
    }

    private static void Stop(Process? process)
    {
        if (process is null)
        {
            return;
        }

        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }

        process.Dispose();
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "EntraSample.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent!;
        }

        throw new InvalidOperationException("EntraSample.sln not found above the test directory.");
    }
}
