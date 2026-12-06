using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sorter.Tests;

internal static class GeneratorConsole
{
    public static async Task<ConsoleResult> RunAsync(params string[] arguments)
    {
        string generatorPath = Path.Combine(AppContext.BaseDirectory, "Generator.dll");
        Assert.True(File.Exists(generatorPath), $"Generator executable assembly was not found at {generatorPath}.");

        ProcessStartInfo startInfo = new()
        {
            FileName = ResolveDotNetHost(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(generatorPath);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = startInfo };
        Assert.True(process.Start(), "The Generator process could not be started.");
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
