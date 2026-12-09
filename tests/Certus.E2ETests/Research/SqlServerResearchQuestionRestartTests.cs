using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Playwright;
using Xunit.Abstractions;
using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

public class SqlServerResearchQuestionRestartTests(ITestOutputHelper output)
{
    internal const string PublishedDashboard = "CERTUS_E11_PUBLISHED_DASHBOARD";
    private const string ListPath = "/research/questions";
    private const string Sample = ManualResearchQuestionCreateTests.Sample;

    [SqlServerRestartFact]
    public async Task Workflow_SqlServerBackedDashboardRestarts_Should_ReopenBothOriginalRecordsWithoutWrites()
    {
        var dashboardRoot = Path.GetFullPath(Environment.GetEnvironmentVariable(PublishedDashboard)!);
        await using var host = new RestartEnvironment(dashboardRoot);
        await host.StartDatabaseAsync();
        var origin = await host.StartDashboardAsync();
        var firstPid = host.DashboardPid;

        using var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(new()
        {
            Channel = Environment.GetEnvironmentVariable("CERTUS_E2E_BROWSER_CHANNEL"),
            Headless = true
        });
        try
        {
            var context = await browser.NewContextAsync(new() { BaseURL = origin.AbsoluteUri });
            await context.RouteAsync("**/*", route =>
                Uri.TryCreate(route.Request.Url, UriKind.Absolute, out var uri) &&
                uri.GetLeftPart(UriPartial.Authority) == origin.GetLeftPart(UriPartial.Authority)
                    ? route.ContinueAsync()
                    : route.AbortAsync());
            var page = await context.NewPageAsync();
            await OpenListAsync(page, () => page.GotoAsync(ListPath));
            var links = page.Locator(".question-list-item a");
            await Expect(links).ToHaveCountAsync(0);

            for (var count = 1; count <= 2; count++)
            {
                await page.GetByLabel("Research question", new() { Exact = true }).FillAsync(Sample);
                await page.GetByRole(AriaRole.Button, new() { Name = "Save question", Exact = true }).ClickAsync();
                await Expect(links).ToHaveCountAsync(count);
            }

            var before = await host.ReadRowsAsync();
            Assert.Equal(2, before.Length);
            Assert.All(before, row => Assert.Equal(Sample, row.Text));
            var newestFirst = before.OrderByDescending(row => row.CreatedAt).ToArray();
            Assert.True(newestFirst[0].CreatedAt > newestFirst[1].CreatedAt);
            for (var index = 0; index < newestFirst.Length; index++)
                await Expect(links.Nth(index)).ToHaveAttributeAsync("href", DetailPath(newestFirst[index].Id));

            await host.StopDashboardAsync();
            Assert.Equal(origin, await host.StartDashboardAsync(origin));
            Assert.NotEqual(firstPid, host.DashboardPid);
            Assert.Equal(before, await host.ReadRowsAsync());
            await OpenListAsync(page, () => page.ReloadAsync());
            await Expect(links).ToHaveCountAsync(2);

            foreach (var row in newestFirst)
            {
                var path = DetailPath(row.Id);
                await page.Locator($".question-list-item a[href='{path}']").ClickAsync();
                await AssertDetailAsync(page, origin, row);
                await page.GetByRole(AriaRole.Link, new() { Name = "Back to research questions", Exact = true }).ClickAsync();
                await page.WaitForURLAsync(new Uri(origin, ListPath).AbsoluteUri);
                await Expect(links).ToHaveCountAsync(2);
            }

            foreach (var row in newestFirst)
            {
                var response = await page.GotoAsync(DetailPath(row.Id));
                Assert.True(response?.Ok, "The original detail URL must still resolve.");
                await AssertDetailAsync(page, origin, row);
            }

            Assert.Equal(before, await host.ReadRowsAsync());
            output.WriteLine($"Dashboard PID {firstPid} → {host.DashboardPid}. Both original references reopened by list click and direct URL; SQL rows were unchanged.");
        }
        finally
        {
            await browser.CloseAsync();
        }
    }

    private static string DetailPath(Guid id) => $"{ListPath}/{id}";

    private static async Task OpenListAsync(IPage page, Func<Task<IResponse?>> open)
    {
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void ObserveCircuit(object? sender, IWebSocket socket)
        {
            if (new Uri(socket.Url).AbsolutePath != "/_blazor")
                return;

            socket.FrameReceived += (_, frame) =>
            {
                var message = frame.Text ?? (frame.Binary is { } bytes ? System.Text.Encoding.UTF8.GetString(bytes) : string.Empty);
                if (message.Contains("JS.RenderBatch", StringComparison.Ordinal))
                    rendered.TrySetResult();
            };
        }

        page.WebSocket += ObserveCircuit;
        try
        {
            var response = await open();
            Assert.True(response?.Ok, "The published Dashboard must serve the saved list.");
            await rendered.Task.WaitAsync(TimeSpan.FromSeconds(20));
            await page.WaitForFunctionAsync("""
                () => Array.from(document.querySelector('form textarea')?.attributes ?? [])
                    .some(attribute => attribute.name.startsWith('_bl_'))
                """);
        }
        finally
        {
            page.WebSocket -= ObserveCircuit;
        }
    }

    private static async Task AssertDetailAsync(IPage page, Uri origin, SavedQuestion row)
    {
        await page.WaitForURLAsync(new Uri(origin, DetailPath(row.Id)).AbsoluteUri);
        var detail = page.Locator(".question-text");
        await Expect(detail).ToBeVisibleAsync();
        Assert.Equal(row.Text, await detail.TextContentAsync());
        await Expect(page.Locator("time")).ToHaveAttributeAsync("datetime", row.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
    }

    private sealed record SavedQuestion(Guid Id, string Text, DateTime CreatedAt);

    private sealed class RestartEnvironment(string publishedDirectory) : IAsyncDisposable
    {
        private const string Image = "mcr.microsoft.com/mssql/server:2022-latest";
        private const string Database = "CertusE11Restart";
        private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(90);
        private readonly string _container = $"certus-e11-restart-{Guid.NewGuid():N}";
        private readonly string _password = $"LocalE11!{Guid.NewGuid():N}";
        private readonly string _storage = Path.Combine(Path.GetTempPath(), $"certus-e11-restart-{Guid.NewGuid():N}");
        private Process? _dashboard;
        private string _sqlPort = string.Empty;
        private bool _containerStarted;

        public int DashboardPid => _dashboard!.Id;

        public async Task StartDatabaseAsync()
        {
            Assert.True(File.Exists(Path.Combine(publishedDirectory, "Certus.Dashboard.dll")), "Publish the Dashboard before running this check.");
            var context = await DockerAsync(["context", "inspect", "--format", "{{.Endpoints.docker.Host}}"]);
            var environmentHost = Environment.GetEnvironmentVariable("DOCKER_HOST");
            if (!IsLocalDocker(context) || (!string.IsNullOrEmpty(environmentHost) && !IsLocalDocker(environmentHost)))
                throw new InvalidOperationException("The restart test requires a local Docker daemon.");
            await DockerAsync(["image", "inspect", "--format", "{{.Id}}", Image]);
            await DockerAsync(["run", "--detach", "--rm", "--pull", "never", "--name", _container, "--publish", "127.0.0.1::1433",
                "--env", "ACCEPT_EULA=Y", "--env", "MSSQL_PID=Developer", "--env", "MSSQL_SA_PASSWORD", Image], _password);
            _containerStarted = true;
            var binding = Regex.Match(await DockerAsync(["port", _container, "1433/tcp"]), @"^127\.0\.0\.1:(\d+)$");
            Assert.True(binding.Success, "The disposable SQL Server must publish only on loopback.");
            _sqlPort = binding.Groups[1].Value;

            using var deadline = new CancellationTokenSource(StartupTimeout);
            while (true)
            {
                try
                {
                    await using var connection = new SqlConnection(ConnectionString("master"));
                    await connection.OpenAsync(deadline.Token);
                    return;
                }
                catch (SqlException) when (!deadline.IsCancellationRequested)
                {
                    await Task.Delay(500, deadline.Token);
                }
            }
        }

        public async Task<Uri> StartDashboardAsync(Uri? origin = null)
        {
            Assert.Null(_dashboard);
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = publishedDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add(Path.Combine(publishedDirectory, "Certus.Dashboard.dll"));
            start.Environment["DOTNET_ENVIRONMENT"] = "Production";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
            start.Environment["ASPNETCORE_URLS"] = origin?.GetLeftPart(UriPartial.Authority) ?? "http://127.0.0.1:0";
            start.Environment["ConnectionStrings__DefaultConnection"] = ConnectionString(Database);
            start.Environment["DataValidation__StorageRoot"] = Path.Combine(_storage, "validation");
            start.Environment["ResearchIntake__StorageRoot"] = Path.Combine(_storage, "research");

            var listening = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
            var errors = new ConcurrentQueue<string>();
            var process = new Process { StartInfo = start };
            process.OutputDataReceived += (_, args) =>
            {
                var address = Regex.Match(args.Data ?? string.Empty, @"Now listening on: (http://127\.0\.0\.1:\d+)");
                if (address.Success)
                    listening.TrySetResult(new Uri(address.Groups[1].Value));
            };
            process.ErrorDataReceived += (_, args) =>
            {
                if (args.Data is not null)
                    errors.Enqueue(args.Data.Replace(_password, "[redacted]", StringComparison.Ordinal));
            };
            if (!process.Start())
                throw new InvalidOperationException("Unable to start the published Dashboard.");
            _dashboard = process;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            var outcome = await Task.WhenAny(listening.Task, process.WaitForExitAsync()).WaitAsync(StartupTimeout);
            if (outcome != listening.Task)
                throw new InvalidOperationException($"Dashboard exited during startup: {string.Join(Environment.NewLine, errors.TakeLast(8))}");
            return await listening.Task;
        }

        public async Task StopDashboardAsync()
        {
            if (_dashboard is null)
                return;
            using var process = _dashboard;
            _dashboard = null;
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        }

        public async Task<SavedQuestion[]> ReadRowsAsync()
        {
            await using var connection = new SqlConnection(ConnectionString(Database));
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT Id, QuestionText, CreatedAt FROM dbo.ResearchQuestions ORDER BY Id";
            await using var reader = await command.ExecuteReaderAsync();
            var rows = new List<SavedQuestion>();
            while (await reader.ReadAsync())
                rows.Add(new SavedQuestion(reader.GetGuid(0), reader.GetString(1), DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc)));
            return rows.ToArray();
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await StopDashboardAsync();
            }
            finally
            {
                try
                {
                    if (_containerStarted)
                        await DockerAsync(["stop", "--time", "10", _container]);
                }
                finally
                {
                    if (Directory.Exists(_storage))
                        Directory.Delete(_storage, recursive: true);
                }
            }
        }

        private string ConnectionString(string database) =>
            $"Server=127.0.0.1,{_sqlPort};Database={database};User ID=sa;Password={_password};Encrypt=True;TrustServerCertificate=True;Connect Timeout=2";

        private static bool IsLocalDocker(string endpoint) =>
            endpoint.StartsWith("npipe:////./pipe/", StringComparison.OrdinalIgnoreCase) ||
            endpoint.StartsWith("unix:///", StringComparison.Ordinal);

        private static async Task<string> DockerAsync(string[] arguments, string? password = null)
        {
            var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in arguments)
                start.ArgumentList.Add(argument);
            if (password is not null)
                start.Environment["MSSQL_SA_PASSWORD"] = password;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start Docker.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            try
            {
                await process.WaitForExitAsync().WaitAsync(StartupTimeout);
            }
            catch (TimeoutException)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw;
            }
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Docker {arguments[0]} failed: {(await stderr).Trim()}");
            return (await stdout).Trim();
        }
    }
}

internal sealed class SqlServerRestartFactAttribute : FactAttribute
{
    public SqlServerRestartFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlServerResearchQuestionRestartTests.PublishedDashboard)))
            Skip = "Set CERTUS_E11_PUBLISHED_DASHBOARD to opt in to the disposable SQL Server restart check.";
    }
}
