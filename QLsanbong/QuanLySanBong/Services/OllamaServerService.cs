using System.Diagnostics;
using System.Net;

namespace QuanLySanBong.Services;

/// <summary>Starts the local Ollama server from its configured drive and model folder.</summary>
public sealed class OllamaServerService(
    IConfiguration configuration,
    IHttpClientFactory clients,
    ILogger<OllamaServerService> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(35);
    private readonly string _executablePath = configuration["Ollama:ExecutablePath"] ?? "";
    private readonly string _modelsPath = configuration["Ollama:ModelsPath"] ?? "";
    private readonly string _baseUrl = configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/";
    private Process? _managedProcess;
    private bool _ownsManagedProcess;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EnsureServerAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not start or reach Ollama from the configured D: location.");
            }

            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task EnsureServerAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_executablePath) || !File.Exists(_executablePath))
        {
            logger.LogError("Ollama executable was not found at configured path {Path}.", _executablePath);
            return;
        }

        var targetPath = Path.GetFullPath(_executablePath);
        StopProcessesFromOtherLocations(targetPath);

        if (_managedProcess is { HasExited: false } && await IsApiReadyAsync(cancellationToken))
            return;

        if (_managedProcess is null || _managedProcess.HasExited)
        {
            _managedProcess?.Dispose();
            _managedProcess = FindConfiguredProcess(targetPath);
            if (_managedProcess is null)
            {
                _managedProcess = StartConfiguredProcess(targetPath);
                _ownsManagedProcess = true;
                logger.LogInformation("Started Ollama from {Path} using models at {ModelsPath}.", targetPath, _modelsPath);
            }
            else
            {
                _ownsManagedProcess = false;
                logger.LogInformation("Using the existing Ollama process from {Path}.", targetPath);
            }
        }

        var timeoutAt = DateTime.UtcNow + StartupTimeout;
        while (DateTime.UtcNow < timeoutAt && !cancellationToken.IsCancellationRequested)
        {
            if (!_managedProcess.HasExited && await IsApiReadyAsync(cancellationToken))
            {
                logger.LogInformation("Ollama API is ready at {BaseUrl}.", _baseUrl);
                return;
            }

            if (_managedProcess.HasExited)
            {
                logger.LogWarning("The Ollama process from {Path} exited during startup with code {ExitCode}.",
                    targetPath, _managedProcess.ExitCode);
                _managedProcess.Dispose();
                _managedProcess = null;
                _ownsManagedProcess = false;
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        logger.LogWarning("Ollama did not become ready within {TimeoutSeconds} seconds.", StartupTimeout.TotalSeconds);
        if (_ownsManagedProcess && _managedProcess is { HasExited: false })
        {
            try
            {
                _managedProcess.Kill(entireProcessTree: true);
                _managedProcess.WaitForExit(5000);
            }
            catch (InvalidOperationException)
            {
            }
        }
        _managedProcess?.Dispose();
        _managedProcess = null;
        _ownsManagedProcess = false;
    }

    private Process StartConfiguredProcess(string targetPath)
    {
        var workingDirectory = Path.GetDirectoryName(targetPath)!;
        var startInfo = new ProcessStartInfo
        {
            FileName = targetPath,
            Arguments = "serve",
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        if (!string.IsNullOrWhiteSpace(_modelsPath))
            startInfo.Environment["OLLAMA_MODELS"] = _modelsPath;

        return Process.Start(startInfo)
            ?? throw new InvalidOperationException("Windows could not start the configured Ollama process.");
    }

    private void StopProcessesFromOtherLocations(string targetPath)
    {
        foreach (var process in Process.GetProcessesByName("ollama"))
        {
            using (process)
            {
                try
                {
                    var filePath = process.MainModule?.FileName;
                    if (string.IsNullOrWhiteSpace(filePath))
                        continue;
                    var processPath = Path.GetFullPath(filePath);
                    if (string.Equals(processPath, targetPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    logger.LogInformation("Stopping Ollama running from {OldPath}; switching to {NewPath}.", processPath, targetPath);
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
                catch (InvalidOperationException)
                {
                }
                catch (System.ComponentModel.Win32Exception exception)
                {
                    logger.LogWarning(exception, "Could not stop an Ollama process running from a different path.");
                }
            }
        }

    }

    private static Process? FindConfiguredProcess(string targetPath)
    {
        foreach (var process in Process.GetProcessesByName("ollama"))
        {
            var matchesPath = false;
            try
            {
                var filePath = process.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(filePath) && string.Equals(
                        Path.GetFullPath(filePath), targetPath, StringComparison.OrdinalIgnoreCase))
                    matchesPath = true;
            }
            catch (InvalidOperationException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            if (matchesPath)
                return process;

            process.Dispose();
        }

        return null;
    }

    private async Task<bool> IsApiReadyAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            using var response = await clients.CreateClient("Ollama").GetAsync("api/tags", timeout.Token);
            return response.StatusCode == HttpStatusCode.OK;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
