# Large File Generator and Sorter

This solution contains two independent .NET 10 console applications:

- **Generator** writes reproducible number-and-text Records without exceeding a maximum byte count.
- **Sorter** orders Records with bounded-memory external merge sort: parallel RecordBatch sorting into binary SortedFiles, then a priority-queue k-way merge.

Start with [how it works](docs/how-it-works.md) for the algorithm, the memory and disk model, and tuning advice.

## Project structure

The code is organised by feature (vertical slices). Each slice owns its logic and its file I/O.

| Folder | What it contains |
| --- | --- |
| `LargeFileSorting/Records` | `Record` (parsing and ordering) and `RecordReader` (strict UTF-8 line input) |
| `LargeFileSorting/Generation` | `GeneratorOptions` and the seeded duplicate-pair `RecordGenerator` |
| `LargeFileSorting/Sorting` | `SorterOptions`, `ExternalSorter`, `SortedFileCreator`, `SortedFileMerger`, `RecordBatch`, and the binary SortedFile reader and writer |
| `LargeFileSorting/Files` | `StagedOutputFile`, which publishes output only after success and is shared by both applications |
| `LargeFileSorting/CommandLine` | `CommandLineOptions`, the paired `--option value` parser |
| `Generator`, `Sorter` | `Program.cs` composition roots: parse options, construct the feature objects, report errors |
| `tests/Unit` | Record parsing and ordering, RecordReader framing and limits, generator guarantees, RecordBatch capacity, the SortedFile format, SortedFile creation and multi-pass merging |
| `tests/Integration` | Runs both console applications as processes and checks files, exit codes, and diagnostics |
| `benchmarks/LargeFileSorting.Benchmarks` | Manual BenchmarkDotNet comparisons of workers, memory, and files per merge |

Objects are constructed explicitly in each `Program.cs`. There is no dependency-injection container, because each application composes only a few objects with a single lifetime.

## Build and test

Install the .NET 10 SDK, then run from the repository root:

```powershell
dotnet build .\LargeFileSorting.slnx --configuration Release
dotnet test .\LargeFileSorting.slnx --configuration Release
```

The test suite uses small temporary files. It forces multiple RecordBatches and merge passes through small `--memory` and `--max-files-per-merge` values, and does not need a large input.

## Run from Visual Studio or Rider

Both console projects include IDE launch profiles:

1. Set **Generator** as the startup project, select **Generate sample file**, and run it. This creates `sample-input.txt` (at most 1 MiB, fixed seed) in the solution directory.
2. Set **Sorter** as the startup project, select **Sort sample file**, and run it. This creates `sample-output.txt` in the solution directory.

Neither application overwrites existing files, so delete both sample files before repeating the workflow.

## Quick start

```powershell
dotnet run --project .\Generator\Generator.csproj --configuration Release -- --output .\records.txt --size 1048576 --seed 42
dotnet run --project .\Sorter\Sorter.csproj --configuration Release -- --input .\records.txt --output .\sorted.txt
```

## Generator

```text
Generator --output <path> --size <bytes> [--seed <integer>]
```

| Option | Required | Meaning | Default |
| --- | --- | --- | --- |
| `--output` | Yes | Destination for the generated UTF-8 file. Its parent directory must exist, and the path must not already exist. | None |
| `--size` | Yes | Maximum size in **bytes**. It must be large enough for one duplicate-text pair. | None |
| `--seed` | No | 32-bit seed for the local pseudo-random generator. | Chosen automatically |

Generator prints `Seed: <integer>` after success. Running again with that seed and the same size reproduces the file byte for byte.

Records are written in pairs that share the same text and have independent non-negative numbers, so every file contains duplicate texts. Texts come from a seeded pool of 1 024 phrases of one to three words, including non-ASCII words. A pair is written only if both complete LF-terminated Records fit, so the file can be smaller than `--size` by less than one pair. Nothing is padded or truncated.

## Sorter

```text
Sorter --input <path> --output <path> [--memory <bytes>] [--workers <count>] [--temp-directory <path>] [--max-files-per-merge <count>]
```

| Option | Required | Meaning | Default |
| --- | --- | --- | --- |
| `--input` | Yes | Existing input file. It is read sequentially and never modified. | None |
| `--output` | Yes | New output path. It must differ from the input and must not exist, and its parent directory must exist. | None |
| `--memory` | No | Approximate budget in **bytes** for Records held in memory, shared equally by the workers. | `268435456` (256 MiB) |
| `--workers` | No | Number of threads that sort RecordBatches in parallel. | The smaller of the logical processor count and `4` |
| `--temp-directory` | No | Existing directory under which a unique working directory is created and removed. | The system temporary directory |
| `--max-files-per-merge` | No | Maximum number of SortedFiles open in one merge; at least `2`. | `128` |

The output is written to a hidden staging file in the destination directory and renamed only after the merge succeeds. After any failure, the staging file and all temporary SortedFiles are removed, and the input is untouched.

## Record format and ordering

```text
<non-negative decimal long>.<optional one ASCII space><nonempty text>
```

- Accepted examples: `415.Apple`, `415. Apple`, `0.A`, `9223372036854775807. Maximum`.
- The first dot is the delimiter; later dots belong to the text. At most one space may follow it. All other whitespace is part of the text and is never trimmed.
- Blank lines, missing delimiters, empty text, extra delimiter spaces, signs, and numbers above `long.MaxValue` stop the sort. The error names the line number and the reason.
- Input must be valid UTF-8. An initial UTF-8 byte-order mark, CRLF line endings, and an unterminated final line are accepted.
- Output is UTF-8 without a byte-order mark, with every Record ending in LF. Each Record's original content is preserved exactly; `415.Apple` is not rewritten to `415. Apple`.

Ordering compares the text with `StringComparison.Ordinal` (case-sensitive, culture-independent), then the number ascending. Records with equal text and equal number may appear in either order.

## Memory, disk, and concurrency

- **Memory.** `--memory` bounds Record data: each worker gets a RecordBatch of `memory / workers`, and at most `workers` batches exist at once. Fixed 64 KiB I/O buffers come on top of that: one per worker and one for the reader while creating sorted files, and one per open file plus one writer while merging (about 8 MiB at 128 files). `--memory` is not a hard process-wide limit, because runtime and garbage-collector overhead are not counted.
- **Oversized lines.** A single line too large for one RecordBatch fails with its line number before it is allocated.
- **Disk.** External sorting trades disk for memory. Plan for about 2× the input size in `--temp-directory` plus 1× for the output. Disk-full errors are reported as I/O failures and go through the same cleanup.
- **Concurrency.** Up to `--workers` threads sort and write batches in parallel, taking turns to read the input through `Parallel.ForEach`. Merging is sequential. Extra workers stop helping once the sequential reading and merging dominate; see the measurements below.
- **Interruption.** Ctrl+C or killing the process skips cleanup: the hidden staging file and the working directory remain and can be deleted by hand. SortedFiles that are open at that moment are deleted by the operating system.

## Measured performance

Measured on an i7-11850H (16 logical cores) with an NVMe SSD and a warm file cache. Single runs unless stated, so differences of 1–2 s are noise.

A 20 GiB generated file (619,824,540 Records, seed 42) with default settings:

| Measure | Result |
| --- | --- |
| Generation | 78 s |
| Sort | 640 s (about 32 MB/s), 1,334 SortedFiles, two merge passes |
| Peak process memory | 862 MB |
| Peak temporary disk | 25.2 GiB (1.26× the input) |
| Verification | An independent checker confirmed the output is ordered and holds exactly the input's Records |

The 1 GiB sort takes about 24 s, so 20 GiB taking 640 s is about 1.3× a linear projection: the second merge pass rereads and rewrites everything once more. Memory stays flat as the input grows.

Workers on a 1 GiB file (seed 42):

| Workers | `--memory` | Time |
| --- | --- | --- |
| 1 | 256 MiB | 45.0 s |
| 2 | 256 MiB | 29.7 s |
| 4 | 256 MiB | 23.6 s |
| 8 | 256 MiB | 28.2 s |
| 16 | 256 MiB | 30.8 s |
| 8 | 1 GiB | 22.4 s |
| 16 | 1 GiB | 24.4 s |

Creating sorted files scales from 34 s with one worker to 13 s with four; the sequential merge takes about 9 s regardless. Beyond four workers the sequential parts dominate and smaller batches add merge work, which is why the default is at most four.

I/O buffer size on the same file, 4 workers, three runs each: 4 KiB averaged 26.0 s, 64 KiB 24.3 s, 1 MiB 24.5 s. 64 KiB removes most per-call overhead; larger buffers did not help.

## Exit codes

Both applications return `0` only after the output has been published. Invalid arguments, missing paths, malformed input, and I/O failures return `1`, with the diagnostic on standard error.

## Optional benchmarks

`LargeFileSorting.Benchmarks` is a manual BenchmarkDotNet console project; `dotnet test` never runs it. Each class varies one setting:

| Class | Varied | Fixed |
| --- | --- | --- |
| `WorkerCountBenchmarks` | workers `1, 2, 4, 8` | 256 MiB, 128 files per merge |
| `MemoryBudgetBenchmarks` | memory `64, 256, 1024` MiB | 4 workers, 128 files per merge |
| `MaxFilesPerMergeBenchmarks` | files per merge `16, 128` | 256 MiB, 4 workers |

```powershell
dotnet run --project .\benchmarks\LargeFileSorting.Benchmarks\LargeFileSorting.Benchmarks.csproj --configuration Release -- --smoke --filter "*WorkerCountBenchmarks*"
dotnet run --project .\benchmarks\LargeFileSorting.Benchmarks\LargeFileSorting.Benchmarks.csproj --configuration Release -- --fixture-size-mib 500 --filter "*"
```

`--smoke` uses a 1 MiB fixture and one iteration; the default fixture is 500 MiB with three iterations. Fixtures are generated once per class with seed `2026`, outside the measured iterations. Reports, including `MemoryDiagnoser` allocations, are written to `BenchmarkDotNet.Artifacts`. Results describe warm-cache behaviour on the machine that ran them and should not be extrapolated linearly to 100 GB.
