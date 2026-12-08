# External sorting implementation guide

This guide explains how the current Generator and Sorter implementations work, where batching and parallelism happen, and how the resource options trade CPU, RAM, temporary disk space, and disk I/O. Start with the [terminology and walkthrough](external-sorting-terminology.md) if Chunks, Sorted Runs, Record heads, buffers, or merge levels are unfamiliar.

## 1. Architecture: feature folders in Application and Infrastructure

The solution contains two thin console executables and two class libraries:

| Project | Feature folders and responsibilities |
| --- | --- |
| `LargeFileSorting.Application` | `Records`: Record rules and memory estimates; `Generation`: seeded generation and options; `Sorting`: Chunks, the worker pipeline, merge planning, merging, and sort options |
| `LargeFileSorting.Infrastructure` | `Records`: UTF-8 input; `Generation`: staged text output; `Sorting`: binary run serialization and I/O, staged final output, working directories, and storage checks; `Files`: new-output validation |
| `Generator` | Generator argument parsing, diagnostics, and composition |
| `Sorter` | Sorter argument parsing, diagnostics, storage preflight, and composition |

Both executables reference Application and Infrastructure. Infrastructure references Application, and Application has no project reference to Infrastructure. `PairedOptionParser` remains shared console source linked into both executables.

Application defines `IGenerationOutput` for generated Records and `ISortingFiles` for sorting files. The sorting factory exposes focused input, run-reader, run-writer, and final-output ports. Infrastructure provides the concrete adapters, so algorithms do not open streams, serialize Records, delete files, or publish staged output. There is no general-purpose file-system abstraction.

`ExternalSorter.Sort(options, workingDirectory, files)` is the Sorter's main module interface. Its caller does not need to know about channels, workers, Chunks, binary runs, priority queues, or intermediate merges. `RecordGenerator.Generate(options, output)` is the corresponding generation interface.

Feature folders keep related behavior together in each project: a change to Record rules, generation, run creation, or merging has a clear home without mixing file adapters into the algorithms.

## 2. The complete pipeline

```text
Generator
  single-threaded pseudo-random Records
  -> staged UTF-8 text file
  -> published input file

Sorter
  one sequential UTF-8 input reader
  -> bounded in-memory Chunks
  -> bounded channel, capacity = worker count
  -> up to W concurrent workers:
       sort one Chunk in memory
       -> write one already-sorted binary run per Chunk
  -> sequential intermediate k-way merges, if needed
  -> sequential final k-way merge
  -> staged UTF-8 text output
  -> publish the completed output
```

The most important distinction is:

> The Sorter never writes an unsorted temporary run. A Chunk is sorted in memory before its worker opens a `SortedRunWriter`.

The Generator writes the generally unsorted source file, but that is the requested test input, not an internal Sorter spill file.

## 3. Generator

`GeneratorApplication` parses `--output`, `--size`, and optional `--seed`. `RecordGenerator` in Application generates Records sequentially through `IGenerationOutput`; `StagedGenerationOutput` in Infrastructure writes and publishes the text file.

### Phrase pool and duplicate pairs

`CreatePhrasePool` creates `PhrasePoolSize` phrases, currently 32, from the built-in word list. Each generation iteration:

1. Selects one phrase.
2. Generates two independent non-negative numbers.
3. Creates two Records with the same text.
4. Computes the exact UTF-8 size of both Records and their LF terminators.
5. Writes the pair only if the complete pair fits within the remaining `--size` budget.

This guarantees duplicate-text pairs and exercises the Sorter's numeric tie-breaker.

### Size and publication

`--size` is a maximum, not an exact target:

- No truncated Record or padding is emitted.
- The file can be smaller than requested by less than the next pair.
- If the first pair cannot fit, generation fails.
- The output is staged and moved to the requested path only after success.
- Existing output paths are not overwritten.

Generation is deliberately single-threaded. Its memory usage depends on the phrase pool, current pair, and output buffer—not the requested file size. `OutputBufferSizeBytes` names the 64 KiB output buffer.

## 4. How the Sorter forms batches

A batch is called a **Chunk**. It is a bounded in-memory list of complete Records, not a file and not a fixed input-byte range.

### Record representation

Each `Record` contains:

- `Number`: the parsed non-negative `long`.
- `Text`: the parsed string key.
- `OriginalContent`: the original line without its line ending.

`RecordComparer` compares `Text` with `StringComparer.Ordinal`, then compares `Number` ascending when texts are equal. The same comparer is used for Chunk sorting and every merge.

`OriginalContent` is retained so sorting never rewrites delimiter spacing, numeric text, later dots, or text whitespace.

### Chunk memory calculation

Let:

- `M` = `--memory`.
- `W` = `--workers`.
- `Q` = channel capacity, currently `W`.
- `B` = `FileBuffer.SizeBytes`, currently 65,536 bytes.
- `T` = `ReaderAndTransitionChunkSlots`, currently 2.

`ChunkPipeline.CreateSortedRuns` first reserves one input buffer and one initial run-writer buffer per worker:

```text
reserved I/O = (W + 1) * B
```

It then divides the remaining budget among queued Chunks, actively sorted Chunks, and conservative reader/transition slots:

```text
Chunk slots = Q + W + T
            = W + W + 2
            = 2W + 2

Chunk allowance A = floor((M - reserved I/O) / Chunk slots)
```

Therefore, `--memory` is not a per-Chunk size. At a fixed memory budget, increasing workers reduces each Chunk's allowance.

### Per-Record and per-Chunk estimates

`RecordMemory.EstimateBytes` calculates:

```text
E(record) =
    RecordOverheadBytes
    + Utf16CodeUnitSizeBytes * (OriginalContent.Length + Text.Length)
```

Currently:

- `RecordOverheadBytes` = 128.
- `Utf16CodeUnitSizeBytes` = 2.
- Each new Chunk starts with `CollectionOverheadBytes` = 256.

A Record is added only if:

```text
256 + sum(E(all Records in the Chunk)) <= A
```

`RecordReader` also receives a conservative raw UTF-8 limit derived from the Chunk allowance:

```text
maximum raw Record bytes =
    max(0, floor((A - RecordOverheadBytes) / MaximumEstimatedMemoryPerUtf8Byte))
```

`MaximumEstimatedMemoryPerUtf8Byte` is currently 4. This limit is enforced progressively while reading, before the Record buffer can grow toward the input file size. A larger configured budget permits larger Records; there is no fixed 256 MiB Record cap.

### Sequential reading and backpressure

`ReadChunksAsync` is the only input producer. For every Record:

1. Update the maximum observed Record estimate for later merge planning.
2. If the Record does not fit and the current Chunk is nonempty, enqueue that Chunk.
3. Start a new Chunk.
4. Reject the Record if it cannot fit even an empty Chunk.
5. Otherwise, add it.

At EOF, the final nonempty Chunk is enqueued and the channel is completed.

The channel is bounded. When it is full, `WriteAsync` waits, so the reader cannot keep allocating Chunks faster than workers process them.

## 5. What happens in parallel

`CreateSortedRunsAsync` starts:

- One sequential input producer.
- `W` workers.
- A wait for the producer and all workers before merging starts.

Each worker independently:

1. Reads a `ChunkWorkItem` from the channel.
2. Calls `Chunk.Sort()`.
3. Creates `run-<run-number>.bin` in the unique working directory.
4. Writes every sorted Record to that file.
5. Adds the run path to a `ConcurrentBag<string>`.

Consequences:

- Input parsing and Chunk formation are sequential.
- Reading can overlap sorting and run writing.
- Different Chunks can be sorted concurrently.
- Different workers can write different Sorted Runs concurrently.
- One worker sorts and writes one Chunk before taking another.
- Workers never share a run writer.
- Intermediate merge groups and final output are not parallelized.

Run numbers come from input Chunk order, not worker identity. The `ConcurrentBag` does not preserve run-path ordering, so intermediate group membership can vary. This does not affect sorted correctness.

## 6. What is stored in a Sorted Run

`SortedRunFormat.Write` stores each Record as:

1. A one-byte Record marker.
2. An eight-byte number.
3. A length-prefixed UTF-8 `Text` string.
4. A length-prefixed UTF-8 `OriginalContent` string.

The format preserves both parsed keys and exact output content without delimiter escaping.

This is a deliberate trade-off: storing both strings simplifies merging and output preservation, but a binary run can be larger than the source text. Reparsing original content during merges could reduce run size at the cost of additional CPU and more coupled code.

## 7. How the priority queue fetches the smallest Record

Every intermediate and final merge uses:

```text
PriorityQueue<ISortedRunReader, Record>
```

The priority is the current Record. The element is the reader that supplied it.

### Initialization

For every run in the current merge group:

1. Open a `SortedRunReader` with the planned buffer size.
2. Read its first binary Record.
3. Enqueue that reader with its first Record as the priority.
4. Close and delete an empty run immediately.

The queue therefore contains at most one current head per open run.

### Merge loop

While the queue is nonempty:

1. `TryDequeue` returns the reader whose current Record is the global smallest among all current run heads.
2. Write that Record to the intermediate run or final output.
3. Advance only that same reader by one binary Record.
4. If another Record exists, enqueue that reader with its new head.
5. Otherwise, close and delete the exhausted run.

No complete run is loaded into memory. `SortedRunReader` uses a buffered stream, while `SortedRunFormat.Read` logically advances one Record at a time.

Other run readers do not move when a Record is emitted. Larger heads remain in the queue, and unread Records remain in their runs on disk.

## 8. Initial runs, intermediate merges, and final output

| Phase | Input | Operation | Execution | Output |
| --- | --- | --- | --- | --- |
| Initial run creation | Unsorted in-memory Chunks | `List<Record>.Sort` | Up to `W` workers | Binary `run-*.bin` |
| Intermediate merge | Already-sorted binary runs | Priority-queue k-way merge | Sequential, one group at a time | Binary `merge-*.bin` |
| Final merge | At most the effective fan-in of sorted runs | Same priority-queue merge | Sequential | UTF-8 `OriginalContent + LF` |

`MergeIntermediateRuns` repeats while the current run count exceeds the effective fan-in:

- Merge consecutive groups of at most the fan-in.
- Carry a singleton group forward without rewriting it.
- Delete consumed input runs as they are exhausted.
- Replace the current list with the larger merged runs.

If a level starts with `R` runs and fan-in is `F`, the next level has:

```text
ceil(R / F) runs
```

The final merge writes through `ISortingOutput`. Infrastructure's `StagedSortingOutput` writes to a staging file in the output directory and publishes it only after complete success.

## 9. Merge memory planning

Merge planning happens after initial run creation, when the Sorter knows:

- `R`: initial run count.
- `H`: maximum observed estimated Record cost.
- `P`: requested `--merge-fan-in`.
- `M`: configured memory budget.

There is no discarded preliminary planning call.

First, reserve one potentially live in-flight Record:

```text
V = M - H, when H < M; otherwise 0
```

The minimum fan-in is `MergeMemoryPlan.MinimumFanIn`, currently 2. `MinimumBufferSizeBytes` is 1.

The useful and affordable fan-in values are:

```text
U = min(P, max(MinimumFanIn, R))
K = floor((V - MinimumBufferSizeBytes) / (H + MinimumBufferSizeBytes))
F = min(U, K)
```

The shared input/intermediate-output buffer size is:

```text
S = min(FileBuffer.SizeBytes, floor((V - F * H) / (F + 1)))
```

The plan fails clearly if fewer than two runs can be merged or no positive buffer fits.

The conservative planned merge relationship is:

```text
F input Record heads
+ 1 in-flight Record
+ F input buffers
+ 1 intermediate output writer buffer

= (F + 1) * H + (F + 1) * S
= (F + 1) * (H + S)
<= M
```

Requested fan-in is a maximum; memory planning can reduce the effective fan-in. The calculated `F` and `S` are reused for intermediate and final merges.

`--memory` remains an approximate sorting budget, not a hard process RSS limit. Final output buffers, runtime allocations, and garbage-collector behavior are outside this formula.

## 10. CPU, RAM, and disk-I/O controls

There is no single CPU-versus-disk toggle. Three options work together.

### `--memory`

Increasing memory:

- Increases each Chunk's allowance.
- Usually produces fewer, larger initial runs.
- Allows larger individual in-memory sorts.
- Can reduce intermediate merge levels and intermediate disk I/O.
- Can allow a higher effective fan-in or larger merge buffers.

It does not create more workers, and it does not substantially change the serialized bytes written by the initial spill: every Record still has to be written once.

### `--workers`

Increasing workers:

- Allows more independent in-memory sorts and run writes to overlap.
- Increases channel capacity because `Q = W`.
- Reserves more writer buffers.
- Increases the Chunk-slot divisor.
- Therefore reduces Chunk allowance at a fixed memory budget and can create more initial runs.

More workers can improve CPU throughput, but they can also increase merge work and compete for disk bandwidth. They do not parallelize input parsing, an individual `List.Sort`, intermediate merges, priority-queue operations, or final output.

### `--merge-fan-in`

Increasing effective fan-in:

- Opens more run readers and file handles.
- Holds more Record heads.
- Increases aggregate merge-buffer requirements.
- Increases priority-queue comparison cost to approximately `O(log F)` per emitted Record.
- Usually reduces merge levels and intermediate read/write volume.

Decreasing fan-in reduces simultaneous readers but usually increases merge depth and disk I/O. For fixed memory, fewer readers can each receive a larger buffer, up to `FileBuffer.SizeBytes`.

Merging remains sequential at every fan-in.

### Temporary and output paths

`--temp-directory` controls where initial and intermediate binary runs are written, read, and deleted. The output path controls final staging and publication.

These options do not change run count or merge depth directly, but device bandwidth and whether input, temporary files, and output share a drive can substantially affect elapsed time.

A sensible starting point is the default 256 MiB memory budget, at most four workers, and fan-in 128. Change one setting at a time and benchmark representative input rather than assuming that more workers or fan-in always improves throughput.

## 11. Concrete example: five initial runs and two intermediate levels

Input:

```text
9. mango
5. apple
8. delta
3. apple
7. zebra
1. apple
6. mango
4. delta
0. delta
2. apple
```

Run with:

```powershell
Sorter --input .\input.txt --output .\sorted.txt `
  --memory 200208 --workers 2 --temp-directory . --merge-fan-in 2
```

Every Record has eight UTF-16 code units in `OriginalContent` and five in `Text`:

```text
E = 128 + 2 * (8 + 5) = 154 estimated bytes
```

For `M = 200,208` and `W = 2`:

```text
reserved I/O = (2 + 1) * 65,536 = 196,608
Chunk slots  = 2 + 2 + 2 = 6
A            = (200,208 - 196,608) / 6 = 600
```

Two Records fit, but three do not:

```text
256 + 2 * 154 = 564 <= 600
256 + 3 * 154 = 718 > 600
```

The five initial runs are therefore:

| Run | Input Records | Sorted run |
| --- | --- | --- |
| 0 | `9. mango`, `5. apple` | `5. apple`, `9. mango` |
| 1 | `8. delta`, `3. apple` | `3. apple`, `8. delta` |
| 2 | `7. zebra`, `1. apple` | `1. apple`, `7. zebra` |
| 3 | `6. mango`, `4. delta` | `4. delta`, `6. mango` |
| 4 | `0. delta`, `2. apple` | `2. apple`, `0. delta` |

The two workers can process these in any order.

With fan-in 2, the merge shape is:

```text
5 initial runs
  -> level 0: merge two pairs; carry one singleton
3 runs
  -> level 1: merge one pair; carry one singleton
2 runs
  -> final merge
1 sorted text output
```

The exact run pairing can vary because run paths are collected concurrently, but the shape and final ordering are fixed.

### Priority-queue microtrace

Suppose one merge receives run 0 and run 1. Their initial heads are:

```text
5. apple <- run 0
3. apple <- run 1
```

The merge proceeds as follows:

1. Emit `3. apple`; advance run 1 and enqueue `8. delta`.
2. Emit `5. apple`; advance run 0 and enqueue `9. mango`.
3. Emit `8. delta`; run 1 reaches EOF and is closed and deleted.
4. Emit `9. mango`; run 0 reaches EOF and is closed and deleted.

That merged run contains:

```text
3. apple
5. apple
8. delta
9. mango
```

Final output:

```text
1. apple
2. apple
3. apple
5. apple
0. delta
4. delta
8. delta
6. mango
9. mango
7. zebra
```

## 12. Disk-space estimation

For input size `I`, `StorageSpace` uses named estimation constants:

```text
maximum Records = floor(I / MinimumEncodedRecordBytes) + 1

serialized run estimate =
    SerializedTextCopies * I
    + maximum Records * SortedRunFormat.SerializedRecordOverheadBytes

temporary estimate =
    TemporaryRunCopies * serialized run estimate
```

Current values include:

- `MinimumEncodedRecordBytes` = 4.
- `SerializedTextCopies` = 2.
- `TemporaryRunCopies` = 2.
- Serialized per-Record overhead = one marker byte + eight number bytes + two maximum five-byte length prefixes = 19 bytes.

The output estimate includes one final terminator byte. Requirements are combined when temporary and output paths share a drive and checked separately otherwise.

This is a conservative free-space preflight, not a total disk-I/O calculation and not a guarantee against later disk-full errors. Multi-pass merging can read and write more cumulative bytes, while deleting exhausted runs reduces concurrent storage over time.

## 13. Current implementation trade-offs

The implementation deliberately favors clarity and correctness:

- Text input is read byte-by-byte through a buffered stream with a per-Record `MemoryStream`. Block-based newline scanning could reduce CPU overhead but would add buffer-boundary complexity.
- Binary runs retain both `Text` and `OriginalContent`. This simplifies merging but increases memory estimates and disk I/O.
- Workers use asynchronous channel coordination around synchronous CPU and file operations. This is straightforward bounded parallelism, not a fully asynchronous I/O pipeline.
- Singleton merge groups are carried forward instead of rewritten, avoiding unnecessary I/O.
- Initial run-path order is not deterministic. Tests verify ordering and the exact Record multiset rather than relying on run grouping or stable equal-key order.

These are candidates for measurement-driven optimization, not prerequisites for understanding or using the algorithm.
