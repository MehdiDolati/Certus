using System.ComponentModel;
using System.Diagnostics;

namespace Certus.Dashboard;

internal static class DevelopmentSqlServerBootstrapper
{
    private static readonly TimeSpan DockerCommandTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan DockerStartupTimeout = TimeSpan.FromMinutes(3);

    public static async Task EnsureStartedAsync(string contentRootPath)
    {
        var composeRoot = FindComposeRoot(contentRootPath);
        await EnsureDockerDaemonIsReadyAsync(composeRoot);

        var composeFile = Path.Combine(composeRoot, "docker-compose.yml");
        var result = await RunDockerAsync(
            composeRoot,
            TimeSpan.FromMinutes(4),
            "compose", "--file", composeFile, "up", "--detach", "--wait", "--wait-timeout", "180", "sqlserver");

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Docker Compose could not start the SQL Server service.{Environment.NewLine}{FormatOutput(result)}");
        }
    }

    private static string FindComposeRoot(string contentRootPath)
    {
        for (var directory = new DirectoryInfo(contentRootPath); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "docker-compose.yml")))
            {
                return directory.FullName;
            }
        }

        throw new FileNotFoundException(
            $"Could not find docker-compose.yml above the Dashboard content root '{contentRootPath}'.");
    }

    private static async Task EnsureDockerDaemonIsReadyAsync(string composeRoot)
    {
        var result = await RunDockerAsync(composeRoot, DockerCommandTimeout, "info");
        if (result.ExitCode == 0)
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw DockerNotReady(result);
        }

        StartDockerDesktop();
        var startupTimer = Stopwatch.StartNew();
        while (startupTimer.Elapsed < DockerStartupTimeout)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
            result = await RunDockerAsync(composeRoot, DockerCommandTimeout, "info");
            if (result.ExitCode == 0)
            {
                return;
            }
        }

        throw new InvalidOperationException(
            $"Docker Desktop did not become ready within {DockerStartupTimeout.TotalMinutes:0} minutes.{Environment.NewLine}" +
            $"Check that Docker Desktop is installed and the current user can run it.{Environment.NewLine}{FormatOutput(result)}");
    }

    private static void StartDockerDesktop()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Docker", "Docker", "Docker Desktop.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "DockerDesktop", "Docker Desktop.exe")
        };
        var executable = candidates.FirstOrDefault(File.Exists);

        if (executable is null)
        {
            throw new InvalidOperationException(
                "Docker is not running and Docker Desktop was not found. Install Docker Desktop, then press F5 again.");
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = true
            });

            if (process is null)
            {
                throw new InvalidOperationException("Windows did not start Docker Desktop.");
            }
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException(
                "Docker is not running and Docker Desktop could not be started. Start Docker Desktop manually, then press F5 again.",
                exception);
        }
    }

    private static async Task<DockerCommandResult> RunDockerAsync(
        string workingDirectory,
        TimeSpan timeout,
        params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "docker",
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Windows could not start the Docker CLI process.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException(
                "The Docker CLI was not found. Install Docker Desktop and ensure its Docker CLI is on PATH.",
                exception);
        }

        using (process)
        using (var cancellation = new CancellationTokenSource(timeout))
        {
            var standardOutput = process.StandardOutput.ReadToEndAsync();
            var standardError = process.StandardError.ReadToEndAsync();

            try
            {
                await process.WaitForExitAsync(cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                }

                await process.WaitForExitAsync();
                throw new TimeoutException(
                    $"The Docker command 'docker {string.Join(' ', arguments)}' did not complete within {timeout}.");
            }

            return new DockerCommandResult(
                process.ExitCode,
                await standardOutput,
                await standardError);
        }
    }

    private static InvalidOperationException DockerNotReady(DockerCommandResult result) =>
        new($"The Docker daemon is not running. Start Docker on this machine, then press F5 again.{Environment.NewLine}{FormatOutput(result)}");

    private static string FormatOutput(DockerCommandResult result)
    {
        var output = string.Join(
            Environment.NewLine,
            new[] { result.StandardOutput.Trim(), result.StandardError.Trim() }
                .Where(text => !string.IsNullOrWhiteSpace(text)));

        return string.IsNullOrWhiteSpace(output) ? "Docker returned no diagnostic output." : output;
    }

    private sealed record DockerCommandResult(int ExitCode, string StandardOutput, string StandardError);
}
