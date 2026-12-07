using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sorter.Tests;

internal sealed record ConsoleResult(int ExitCode, string StandardOutput, string StandardError);

internal static class ConsoleRunner
{
    public static async Task<ConsoleResult> RunAsync(
        string assemblyName,
        string applicationName,
        string[] arguments,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        string assemblyPath = Path.Combine(AppContext.BaseDirectory, assemblyName);
        Assert.True(
            File.Exists(assemblyPath),
            $"{applicationName} executable assembly was not found at {assemblyPath}.");

        ProcessStartInfo startInfo = new()
        {
            FileName = ResolveDotNetHost(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(assemblyPath);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (environment is not null)
        {
            foreach ((string name, string value) in environment)
            {
                startInfo.Environment[name] = value;
            }
        }

        using Process process = new() { StartInfo = startInfo };
        Assert.True(process.Start(), $"The {applicationName} process could not be started.");
        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        return new ConsoleResult(process.ExitCode, await standardOutput, await standardError);
    }

    private static string ResolveDotNetHost()
    {
        if (Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } configuredHost)
        {
            return configuredHost;
        }

        if (Environment.ProcessPath is string processPath &&
            Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        string hostName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        string runtimeDirectory = RuntimeEnvironment.GetRuntimeDirectory();
        string runtimeHost = Path.GetFullPath(Path.Combine(runtimeDirectory, "..", "..", "..", hostName));
        return File.Exists(runtimeHost) ? runtimeHost : hostName;
    }
}
