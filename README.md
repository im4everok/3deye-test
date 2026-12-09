# Large File Generator and Sorter

This solution contains two independent .NET 10 console applications:

- **Generator** writes reproducible number-and-text Records without exceeding a maximum byte count.
- **Sorter** orders Records with bounded-memory external sorting, binary SortedFiles, bounded parallel RecordBatch sorting, and a bounded maximum file count per merge.

For a plain-language explanation, start with [external sorting terminology and walkthrough](docs/external-sorting-terminology.md). The [implementation guide](docs/external-sorting-implementation.md) adds exact memory formulas and class-level details.

## Project structure

| Project or folder | What it contains |
| --- | --- |
| `Application/Records` | Record model, parsing, comparison, and memory estimates |
| `Application/Generation` | Seeded duplicate-pair generation and its output port |
| `Application/Sorting` | Options, RecordBatches, bounded parallel sorting, merge planning, and merging |
| `Infrastructure/Records` | UTF-8 file input through `RecordReader` |
| `Infrastructure/Generation` | Staged text generation output and publication |
| `Infrastructure/Sorting` | File adapters, binary SortedFiles, staged sorted output, storage checks, and cleanup |
| `Generator`, `Sorter` | Thin console applications for arguments, diagnostics, and composition |
| `CommandLine` | The paired-option parser linked into both console applications |
| `benchmarks/LargeFileSorting.Benchmarks` | Manual BenchmarkDotNet comparisons and benchmark-only logical I/O measurements |
| `tests/Integration` | Public console workflows for generation, sorting, external merging, and cleanup |
| `tests/Unit` | Focused RecordReader and MergeResourcePlan tests |

Both console applications reference Application and Infrastructure. Infrastructure references Application; Application does not reference Infrastructure. The console applications compose the algorithms with file adapters through `IGenerationOutput` and `ISortingFiles`.

## Build and test

Install the .NET 10 SDK, then run these commands from the repository root:

```powershell
dotnet build .\LargeFileSorting.slnx --configuration Release
dotnet test .\LargeFileSorting.slnx --configuration Release
dotnet test .\tests\Unit\LargeFileSorting.UnitTests.csproj --configuration Release
dotnet test .\tests\Integration\LargeFileSorting.IntegrationTests.csproj --configuration Release
```

The normal test suite uses small temporary files. It does not require a real 100 GB input and does not run performance benchmarks.

## Run from Visual Studio or Rider

Both console projects include IDE launch profiles:

1. Set **Generator** as the startup project, select **Generate sample file**, and click Run or Debug. This creates `sample-input.txt` in the solution directory with a fixed seed and a maximum size of one MiB.
2. Set **Sorter** as the startup project, select **Sort sample file**, and click Run or Debug. This reads `sample-input.txt` and creates `sample-output.txt` in the solution directory using a 16 MiB memory budget, four workers, and a maximum of 128 files per merge.

The profiles are intended for IDE Run/Debug buttons and use the solution directory as their working directory. Run Generator before Sorter. Because neither application overwrites existing files, delete both sample files before repeating the workflow. Sample outputs are excluded from Git.

To run all benchmark comparisons with the small fixture, select the **Benchmark smoke** profile on `LargeFileSorting.Benchmarks` and click Run or Debug. Reports are written beneath `BenchmarkDotNet.Artifacts` in the solution directory.

## Quick start

The following commands generate a one MiB maximum-size input and sort it with a 16 MiB approximate sorting memory budget, four workers, and a maximum of 128 files per merge:

```powershell
dotnet run --project .\Generator\Generator.csproj --configuration Release -- --output .\records.txt --size 1048576 --seed 42
dotnet run --project .\Sorter\Sorter.csproj --configuration Release -- --input .\records.txt --output .\sorted.txt --memory 16777216 --workers 4 --temp-directory . --max-files-per-merge 128
```

Run the commands from the repository root. The output parent and `--temp-directory` must already exist, and neither requested output may already exist. The Sorter creates and removes its own unique working directory beneath the selected temporary parent.

After building, the applications can also be run directly:

```powershell
dotnet .\Generator\bin\Release\net10.0\Generator.dll --output .\records.txt --size 1048576 --seed 42
dotnet .\Sorter\bin\Release\net10.0\Sorter.dll --input .\records.txt --output .\sorted.txt --memory 16777216 --workers 4 --temp-directory . --max-files-per-merge 128
```

## Generator

```text
Generator --output <path> --size <bytes> [--seed <integer>]
```

| Option | Required | Meaning | Default |
| --- | --- | --- | --- |
| `--output` | Yes | Destination for the generated UTF-8 file. Its parent directory must exist. Existing files and directories are never overwritten. | None |
| `--size` | Yes | Non-negative integer maximum size in **bytes**, not characters or Records. The target must be large enough for one complete duplicate-text pair. | None |
| `--seed` | No | Signed 32-bit integer seed for the local pseudo-random generator. | An automatically selected seed |

Generator prints `Seed: <integer>` to standard output after successful generation. Using the reported seed with the same size reproduces the file. A failed generation does not print a seed.

Generation writes Records in pairs. Both Records in a pair have identical text and independently generated non-negative numbers. Every written Record is complete and LF-terminated. UTF-8 multibyte characters and the LF byte are included in size accounting.

`--size` is a maximum, not an exact target. A pair is written only when both complete Records fit, so the file can be smaller than requested by less than the next pair. There is no padding or truncation. A target too small for the initial pair fails without publishing an output or leaving its staging file.

## Sorter

```text
Sorter --input <path> --output <path> [--memory <bytes>] [--workers <count>] [--temp-directory <path>] [--max-files-per-merge <count>]
```

| Option | Required | Meaning | Default |
| --- | --- | --- | --- |
| `--input` | Yes | Existing input file. It is read sequentially and is never modified. | None |
| `--output` | Yes | New sorted output path. It must differ from the input, its parent directory must exist, and the path must not already exist. | None |
| `--memory` | No | Positive integer approximate sorting memory budget in **bytes**. | `268435456` bytes (256 MiB) |
| `--workers` | No | Positive integer number of bounded RecordBatch-sorting workers. | The smaller of the logical processor count and `4` |
| `--temp-directory` | No | Existing parent beneath which a unique SortedFile working directory is created. | The system temporary directory |
| `--max-files-per-merge` | No | Maximum number of SortedFiles opened by one merge pass; must be at least `2`. | `128` |

The output is staged in the destination directory and published only after the complete merge succeeds. Publication retains existing-output protection, including when another process creates the output during sorting. The input and any pre-existing output are preserved. Incomplete staging files, SortedFiles, and the unique working directory are removed after success or failure wherever the operating system permits cleanup.

## Record format and ordering

A Record contains:

```text
<non-negative decimal long>.<optional one ASCII space><nonempty text>
```

Examples of accepted content are `415.Apple`, `415. Apple`, `0.A`, and `9223372036854775807. Maximum`.

- The number range is `0` through `9223372036854775807` (`long.MaxValue`). Signs, non-decimal prefixes, empty numbers, and overflow are rejected.
- The first dot is the delimiter. Later dots belong to the text.
- Zero or one ASCII space may follow the delimiter. A second immediately following space is rejected. Other whitespace in the text, including tabs and trailing spaces, is data and is not trimmed.
- Blank lines, missing delimiters, empty text, excessive delimiter whitespace, and malformed numbers abort the entire sort. Diagnostics include the one-based input line number and a concise reason.
- Input must be valid UTF-8. One optional initial UTF-8 byte-order mark is accepted. Invalid byte sequences abort the sort.
- LF and CRLF input line endings are accepted, as is an unterminated final Record.
- Sorted output is UTF-8 without a byte-order mark. Every output Record ends with LF. Original Record content is preserved apart from removing the input line ending; delimiter spacing, numeric text, later dots, and text whitespace are not canonicalized.

Ordering uses the complete text with deterministic `StringComparer.Ordinal` semantics: case-sensitive, culture-independent comparison. Equal text is ordered by ascending numeric value. Records for which both text and number are equal have no stable-order guarantee.

## Memory and concurrency guidance

External sorting trades disk I/O and temporary storage for bounded memory. The Sorter reads bounded RecordBatches, sorts them through a bounded worker pipeline, writes binary SortedFiles, and merges at most one current Record per open sorted file through a priority queue. Input reading and final output remain sequential. See the [external sorting implementation guide](docs/external-sorting-implementation.md) for exact memory formulas, a five-file example, and a priority-queue walkthrough.

`--memory` is an **approximate sorting memory budget**, not an exact process-wide memory or RSS limit. During SortedFile creation, the Sorter reserves the 64 KiB input buffer and one 64 KiB SortedFile writer buffer per worker before dividing the remaining budget among the RecordBatch being read, queued RecordBatches, and actively sorted RecordBatches. Individual RecordBatch allowances include estimated object, string, collection, and buffer overhead. Budgets too small for these reservations or the configured worker pipeline fail clearly.

Record reading enforces a conservative limit derived from the configured RecordBatch allowance while bytes are read. A pathological Record that exceeds its allowance fails before the reader grows its buffer toward the input file size; the limit is not fixed at 256 MiB and increases with the configured budget. Runtime, output-writer, and garbage-collector costs are not a hard process-memory cap.

One worker exercises the same correctness path without requiring parallel RecordBatch sorting. More workers can use more CPU and can improve sorting throughput on suitable hardware, but additional parallelism is not guaranteed to be faster; disk bandwidth, small RecordBatches, and merge I/O can dominate. Adjust the memory budget when changing worker counts because their writer buffers and RecordBatch slots participate in the budget.

`--max-files-per-merge` sets the maximum number of open merge inputs. Merge planning includes each input buffer, one intermediate output writer buffer of the same planned size, and conservative complete current Records with both strings, using the largest Record observed during SortedFile creation. The effective limit is reduced when necessary to fit that budget, but never below two; a budget that cannot merge two sorted files fails clearly. Lower values reduce simultaneous readers but create more intermediate merge passes and disk I/O. Higher values reduce merge passes but require more file handles, current Records, and aggregate merge buffers.

## Disk-space and failure behavior

Before processing, the Sorter conservatively estimates storage from the input byte length, the possible Record count, binary SortedFile serialization overhead, intermediate merge copies, and final output bytes. It checks the selected temporary and output drives. Requirements are combined when both locations are on the same drive and checked separately when they are on different drives. A likely shortage produces a nonzero exit and a diagnostic naming the drive, estimated requirement, and available space.

This preflight is deliberately conservative and is not a guarantee against later disk-full failures. Other processes, quotas, changing free space, and runtime I/O errors can still prevent completion. Disk-full and other I/O failures return nonzero, retain the original input and existing output, and use the same staging and temporary-resource cleanup paths.

With untouched input and separate output, the conservative **additional-space budget** is the actual temporary SortedFile bytes, including any intermediate SortedFiles, plus the final output bytes. Actual serialized sorted files can be larger than the source text because they retain parsed keys and original Record content. Exhausted SortedFiles are closed and deleted during merging, which reduces usage over time but does not prove a smaller worst-case peak.

Place `--temp-directory` on a reliable drive with sufficient free space and good sequential I/O. Separate temporary and output drives can distribute capacity and I/O, while a shared drive must have room for the combined requirement. The destination directory also needs space and permission for the staging file because publication occurs only after that file is complete.

## Exit behavior and automation

Both applications return `0` only after successful publication. Invalid arguments, missing paths, malformed input, insufficient-space preflight failures, I/O failures, and internal failures return nonzero. Normal operational information, including the Generator seed, goes to standard output; diagnostics go to standard error.

Neither application has an overwrite mode. Use a new output path for every run. Temporary-directory cleanup applies to resources owned by the application; a requested output path is never used for partial generation or sorting work.

## Optional performance evaluation

Performance measurements are separate from correctness tests. `LargeFileSorting.Benchmarks` is a manual console benchmark, not a test project, and is never run by `dotnet test`. It uses BenchmarkDotNet with one warmup iteration, three measured iterations, one invocation per iteration, standard timing reports, and `MemoryDiagnoser` managed-allocation reports.

Run these commands from the repository root. The smoke command selects a one MiB fixture and one measured iteration, and runs only the four worker-count cases:

```powershell
dotnet run --project .\benchmarks\LargeFileSorting.Benchmarks\LargeFileSorting.Benchmarks.csproj --configuration Release -- --smoke --filter "*WorkerCountBenchmarks*"
```

For the default 500 MiB fixture and all comparisons, run:

```powershell
dotnet run --project .\benchmarks\LargeFileSorting.Benchmarks\LargeFileSorting.Benchmarks.csproj --configuration Release -- --fixture-size-mib 500 --filter "*"
```

Omitting `--fixture-size-mib` also selects 500 MiB. Combine `--smoke --fixture-size-mib 2` to retain one measured iteration with a different small fixture. BenchmarkDotNet arguments such as `--filter` are passed after `--`; `--filter "*"` selects all classes noninteractively. Replace the smoke filter above with `"*MemoryBudgetBenchmarks*"` or `"*MaxFilesPerMergeBenchmarks*"` to run one comparison class. The benchmark job uses the same `dotnet` host that started it, so invoking it with a specific SDK also directs BenchmarkDotNet's generated builds to that SDK.

The three classes deliberately vary only one setting at a time:

| Benchmark class | Varied setting | Fixed settings |
| --- | --- | --- |
| `WorkerCountBenchmarks` | Workers: `1`, `2`, `4`, `8` | 256 MiB memory, `MaxFilesPerMerge = 128` |
| `MemoryBudgetBenchmarks` | Memory: `64`, `256`, `1024` MiB | 4 workers, `MaxFilesPerMerge = 128` |
| `MaxFilesPerMergeBenchmarks` | `MaxFilesPerMerge`: `16`, `128` | 256 MiB memory, 4 workers |

Each benchmark case generates one deterministic fixture with seed `2026` during global setup, outside measured iterations. Warmup and measured iterations share that input but receive new GUID-based output and temporary directories. Iteration cleanup deletes only its own output and temporary workspace; global cleanup deletes the shared fixture afterward. Unique paths prevent repeated iterations from overwriting files. If a run is interrupted, close all benchmark processes and then remove any leftover `large-file-sorting-benchmark-*` directories beneath the system temporary directory. Generated reports are retained.

BenchmarkDotNet writes its normal reports beneath `BenchmarkDotNet.Artifacts`. Each run also creates a separate `BenchmarkDotNet.Artifacts/results/large-file-sorting-<timestamp>-<id>.csv` file. Its rows cover every BenchmarkDotNet engine invocation, including JIT, warmup, measured, and diagnoser invocations; use the invocation number with the engine log and use BenchmarkDotNet's standard summary for measured timing statistics. The CSV records the class and configuration, fixture bytes, stopwatch elapsed time, `Process.TotalProcessorTime` delta for all process threads, logical bytes read and written, initial and IntermediateSortedFile counts, and MergePass count. Logical reads include the input and each SortedFile read; logical writes include initial SortedFiles, IntermediateSortedFiles, and final output. The benchmark-only `CountingSortingFiles` decorator captures file sizes before SortedFiles are deleted. These are logical stream/file bytes, **not physical device I/O**, physical sector counts, or a cache-independent measurement. `MemoryDiagnoser` reports managed allocations; it does **not** report total process memory or peak RSS.

A 500 MiB run requires **several GiB of free space** on the fixture, temporary, and output drives; start with at least **8 GiB free** and allow more when conservative storage preflight or merge settings require it. Iterations are cleaned sequentially, but a live iteration still needs the input, SortedFiles, staging output, and possible intermediate copies. The smoke fixture normally needs less than 100 MiB in addition to build artifacts.

Generation and warmup populate operating-system caches, so the measurements generally describe warm-cache behavior. The first access to a newly generated fixture, storage-device state, other system activity, and later cached runs can still differ. These short runs do not model a controlled cold-cache test.

Do not extrapolate these results linearly to 100 GB. A 500 MiB input has different cache behavior, RecordBatch and MergePass counts, temporary-file concurrency, disk pressure, and garbage-collector behavior. Results also depend on Record sizes, storage latency and bandwidth, CPU count, and free memory; only a representative 100 GB workload on the target machine can validate that scale.
