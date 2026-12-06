using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sorter.Tests;

internal sealed record ConsoleResult(int ExitCode, string StandardOutput, string StandardError);

internal static class SorterConsole
{
    public static async Task<ConsoleResult> RunAsync(params string[] arguments)
    {
        string sorterPath = Path.Combine(AppContext.BaseDirectory, "Sorter.dll");
        Assert.True(File.Exists(sorterPath), $"Sorter executable assembly was not found at {sorterPath}.");

        ProcessStartInfo startInfo = new()
        {
            FileName = ResolveDotNetHost(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(sorterPath);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = startInfo };
        Assert.True(process.Start(), "The Sorter process could not be started.");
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
