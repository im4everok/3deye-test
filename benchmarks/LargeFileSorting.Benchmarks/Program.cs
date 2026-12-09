using System.Runtime.InteropServices;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.CsProj;
using BenchmarkDotNet.Toolchains.DotNetCli;

namespace LargeFileSorting.Benchmarks;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            BenchmarkRunOptions options = BenchmarkRunOptions.Parse(args, out string[] benchmarkArguments);
            Environment.SetEnvironmentVariable(BenchmarkEnvironment.FixtureBytesVariable, options.FixtureSizeBytes.ToString());
            Environment.SetEnvironmentVariable(BenchmarkEnvironment.ResultsPathVariable, options.ResultsPath);
            BenchmarkCsvReporter.Create(options.ResultsPath);

            string dotNetCliPath = ResolveDotNetCliPath();
            Job job = Job.ShortRun
                .WithLaunchCount(1)
                .WithWarmupCount(1)
                .WithIterationCount(options.IterationCount)
                .WithInvocationCount(1)
                .WithUnrollFactor(1)
                .WithRuntime(CoreRuntime.Core10_0)
                .WithToolchain(CsProjCoreToolchain.From(
                    NetCoreAppSettings.NetCoreApp10_0.WithCustomDotNetCliPath(dotNetCliPath)))
                .WithId("LargeFileShort");
            ManualConfig config = ManualConfig.Create(DefaultConfig.Instance).AddJob(job);
            var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly)
                .Run(benchmarkArguments, config)
                .ToArray();
            Console.WriteLine($"Custom CSV: {options.ResultsPath}");
            return summaries.Length == 0 || summaries.Any(summary => summary.HasCriticalValidationErrors) ? 1 : 0;
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine(BenchmarkRunOptions.Usage);
            return 1;
        }
    }

    private static string ResolveDotNetCliPath()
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
