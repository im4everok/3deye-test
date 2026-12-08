# External sorting implementation guide

This guide explains how the current Generator and Sorter implementations work, where batching and parallelism happen, and how the resource options trade CPU, RAM, temporary disk space, and disk I/O. Start with the [terminology and walkthrough](external-sorting-terminology.md) if RecordBatches, SortedFiles, current Records, buffers, or merge passes are unfamiliar.

## 1. Architecture: feature folders in Application and Infrastructure

The solution contains two thin console executables and two class libraries:

| Project | Feature folders and responsibilities |
| --- | --- |
| `LargeFileSorting.Application` | `Records`: Record rules and memory estimates; `Generation`: seeded generation and options; `Sorting`: RecordBatches, the worker pipeline, merge planning, merging, and sort options |
| `LargeFileSorting.Infrastructure` | `Records`: UTF-8 input; `Generation`: staged text output; `Sorting`: binary sorted file serialization and I/O, staged final output, working directories, and storage checks; `Files`: new-output validation |
| `Generator` | Generator argument parsing, diagnostics, and composition |
| `Sorter` | Sorter argument parsing, diagnostics, storage preflight, and composition |

Both executables reference Application and Infrastructure. Infrastructure references Application, and Application has no project reference to Infrastructure. `PairedOptionParser` remains shared console source linked into both executables.

Application defines `IGenerationOutput` for generated Records and `ISortingFiles` for sorting files. The sorting factory exposes focused input, sorted-file reader, sorted-file writer, and final-output ports. Infrastructure provides the concrete adapters, so algorithms do not open streams, serialize Records, delete files, or publish staged output. There is no general-purpose file-system abstraction.

`ExternalSorter.Sort(options, workingDirectory, files)` is the Sorter's main module interface. Its caller does not need to know about channels, workers, RecordBatches, binary sorted files, priority queues, or intermediate merges. `RecordGenerator.Generate(options, output)` is the corresponding generation interface.

Feature folders keep related behavior together in each project: a change to Record rules, generation, sorted file creation, or merging has a clear home without mixing file adapters into the algorithms.

## 2. The complete pipeline

```text
Generator
  single-threaded pseudo-random Records
  -> staged UTF-8 text file
  -> published input file

Sorter
  one sequential UTF-8 input reader
  -> bounded in-memory RecordBatches
  -> bounded channel, capacity = worker count
  -> up to W concurrent workers:
       sort one RecordBatch in memory
       -> write one already-sorted binary sorted file per RecordBatch
  -> sequential intermediate k-way merges, if needed
  -> sequential final k-way merge
  -> staged UTF-8 text output
  -> publish the completed output
```

The most important distinction is:

> The Sorter never writes an unsorted temporary sorted file. A RecordBatch is sorted in memory before its worker opens a `SortedFileWriter`.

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

- No truncated Record or padding is written.
- The file can be smaller than requested by less than the next pair.
- If the first pair cannot fit, generation fails.
- The output is staged and moved to the requested path only after success.
- Existing output paths are not overwritten.

Generation is deliberately single-threaded. Its memory usage depends on the phrase pool, current pair, and output buffer—not the requested file size. `OutputBufferSizeBytes` names the 64 KiB output buffer.

## 4. How the Sorter forms batches

A batch is called a **RecordBatch**. It is a bounded in-memory list of complete Records, not a file and not a fixed input-byte range.

### Record representation

Each `Record` contains:

- `Number`: the parsed non-negative `long`.
- `Text`: the parsed string key.
- `OriginalContent`: the original line without its line ending.

`RecordComparer` compares `Text` with `StringComparer.Ordinal`, then compares `Number` ascending when texts are equal. The same comparer is used for RecordBatch sorting and every merge.

`OriginalContent` is retained so sorting never rewrites delimiter spacing, numeric text, later dots, or text whitespace.

### RecordBatch memory calculation

Let:

- `M` = `--memory`.
- `W` = `--workers`.
- `Q` = channel capacity, currently `W`.
- `B` = `FileBuffer.SizeBytes`, currently 65,536 bytes.
- `T` = `ReaderAndTransitionBatchSlots`, currently 2.

`BatchPipeline.CreateSortedFiles` first reserves one input buffer and one initial sorted-file writer buffer per worker:

```text
reserved I/O = (W + 1) * B
```

It then divides the remaining budget among queued RecordBatches, actively sorted RecordBatches, and conservative reader/transition slots:

```text
RecordBatch slots = Q + W + T
            = W + W + 2
            = 2W + 2

RecordBatch allowance A = floor((M - reserved I/O) / RecordBatch slots)
```

Therefore, `--memory` is not a per-RecordBatch size. At a fixed memory budget, increasing workers reduces each RecordBatch's allowance.

### Per-Record and per-RecordBatch estimates

`RecordMemory.EstimateBytes` calculates:

```text
E(record) =
    RecordOverheadBytes
    + Utf16CodeUnitSizeBytes * (OriginalContent.Length + Text.Length)
```

Currently:

- `RecordOverheadBytes` = 128.
- `Utf16CodeUnitSizeBytes` = 2.
- Each new RecordBatch starts with `CollectionOverheadBytes` = 256.

A Record is added only if:

```text
256 + sum(E(all Records in the RecordBatch)) <= A
```

`RecordReader` also receives a conservative raw UTF-8 limit derived from the RecordBatch allowance:

```text
maximum raw Record bytes =
    max(0, floor((A - RecordOverheadBytes) / MaximumEstimatedMemoryPerUtf8Byte))
```

`MaximumEstimatedMemoryPerUtf8Byte` is currently 4. This limit is enforced progressively while reading, before the Record buffer can grow toward the input file size. A larger configured budget permits larger Records; there is no fixed 256 MiB Record cap.

### Sequential reading and backpressure

`ReadRecordBatchesAsync` is the only input producer. For every Record:

1. Update the maximum observed Record estimate for later merge planning.
2. If the Record does not fit and the current RecordBatch is nonempty, enqueue that RecordBatch.
3. Start a new RecordBatch.
4. Reject the Record if it cannot fit even an empty RecordBatch.
5. Otherwise, add it.

At EOF, the final nonempty RecordBatch is enqueued and the channel is completed.

The channel is bounded. When it is full, `WriteAsync` waits, so the reader cannot keep allocating RecordBatches faster than workers process them.

## 5. What happens in parallel

`CreateSortedFilesAsync` starts:

- One sequential input producer.
- `W` workers.
- A wait for the producer and all workers before merging starts.

Each worker independently:

1. Reads a `BatchWorkItem` from the channel.
2. Calls `RecordBatch.Sort()`.
3. Creates `sorted-<sorted-file-number>.bin` in the unique working directory.
4. Writes every sorted Record to that file.
5. Adds the sorted file path to a `ConcurrentBag<string>`.

Consequences:

- Input parsing and RecordBatch formation are sequential.
- Reading can overlap sorting and sorted file writing.
- Different RecordBatches can be sorted concurrently.
- Different workers can write different SortedFiles concurrently.
- One worker sorts and writes one RecordBatch before taking another.
- Workers never share a sorted file writer.
- Intermediate merge groups and final output are not parallelized.

Sorted file numbers come from input RecordBatch order, not worker identity. The `ConcurrentBag` does not preserve sorted-file-path ordering, so intermediate group membership can vary. This does not affect sorted correctness.

## 6. What is stored in a SortedFile

`SortedFileFormat.Write` stores each Record as:

1. A one-byte Record marker.
2. An eight-byte number.
3. A length-prefixed UTF-8 `Text` string.
4. A length-prefixed UTF-8 `OriginalContent` string.

The format preserves both parsed keys and exact output content without delimiter escaping.

This is a deliberate trade-off: storing both strings simplifies merging and output preservation, but a binary sorted file can be larger than the source text. Reparsing original content during merges could reduce sorted file size at the cost of additional CPU and more coupled code.

## 7. How the priority queue fetches the smallest Record

Every intermediate and final merge uses:

```text
PriorityQueue<ISortedFileReader, Record>
```

The priority is the current Record. The element is the reader that supplied it.

### Initialization

For every sorted file in the current merge group:

1. Open a `SortedFileReader` with the planned buffer size.
2. Read its first binary Record.
3. Enqueue that reader with its first Record as the priority.
4. Close and delete an empty sorted file immediately.

The queue therefore contains at most one current Record per open sorted file.

### Merge loop

While the queue is nonempty:

1. `TryDequeue` returns the reader whose current Record is the global smallest among the current Records from all sorted files.
2. Write that Record to the intermediate sorted file or final output.
3. Advance only that same reader by one binary Record.
4. If another Record exists, enqueue that reader with its new current Record.
5. Otherwise, close and delete the exhausted sorted file.

No complete sorted file is loaded into memory. `SortedFileReader` uses a buffered stream, while `SortedFileFormat.Read` logically advances one Record at a time.

Other sorted file readers do not move when a Record is written. Larger current Records remain in the queue, and unread Records remain in their sorted files on disk.

## 8. Initial sorted files, intermediate merges, and final output

| Phase | Input | Operation | Execution | Output |
| --- | --- | --- | --- | --- |
| Initial sorted file creation | Unsorted in-memory RecordBatches | `List<Record>.Sort` | Up to `W` workers | Binary `sorted-*.bin` |
| Intermediate merge | Already-sorted binary sorted files | Priority-queue k-way merge | Sequential, one group at a time | Binary `merge-pass-*.bin` |
| Final merge | At most the effective maximum number of sorted files | Same priority-queue merge | Sequential | UTF-8 `OriginalContent + LF` |

`MergeIntermediateSortedFiles` repeats while the current sorted file count exceeds the effective maximum files per merge:

- Merge consecutive groups of at most the maximum files per merge.
- Carry a singleton group forward without rewriting it.
- Delete consumed input sorted files as they are exhausted.
- Replace the current list with the larger merged sorted files.

If a merge pass starts with `R` sorted files and maximum files per merge is `F`, the next merge pass has:

```text
ceil(R / F) sorted files
```

The final merge writes through `ISortingOutput`. Infrastructure's `StagedSortingOutput` writes to a staging file in the output directory and publishes it only after complete success.

## 9. Merge memory planning

`MaxFilesPerMerge` is called `fan-in` in external-sorting literature.

Merge planning happens after initial sorted file creation, when the Sorter knows:

- `R`: initial sorted file count.
- `H`: maximum observed estimated Record cost.
- `P`: requested `--max-files-per-merge`.
- `M`: configured memory budget.

There is no discarded preliminary planning call.

First, reserve one potentially live in-flight Record:

```text
V = M - H, when H < M; otherwise 0
```

The minimum files per merge is `MergeResourcePlan.MinimumFilesPerMerge`, currently 2. `MinimumBufferSizeBytes` is 1.

The useful and affordable maximum files per merge values are:

```text
U = min(P, max(MinimumFilesPerMerge, R))
K = floor((V - MinimumBufferSizeBytes) / (H + MinimumBufferSizeBytes))
F = min(U, K)
```

The shared input/intermediate-output buffer size is:

```text
S = min(FileBuffer.SizeBytes, floor((V - F * H) / (F + 1)))
```

The plan fails clearly if fewer than two sorted files can be merged or no positive buffer fits.

The conservative planned merge relationship is:

```text
F input current Records
+ 1 in-flight Record
+ F input buffers
+ 1 intermediate output writer buffer

= (F + 1) * H + (F + 1) * S
= (F + 1) * (H + S)
<= M
```

The requested MaxFilesPerMerge is an upper bound; memory planning can reduce the effective limit. The calculated `F` and `S` are reused for intermediate and final merges.

`--memory` remains an approximate sorting budget, not a hard process RSS limit. Final output buffers, runtime allocations, and garbage-collector behavior are outside this formula.

## 10. CPU, RAM, and disk-I/O controls

There is no single CPU-versus-disk toggle. Three options work together.

### `--memory`

Increasing memory:

- Increases each RecordBatch's allowance.
- Usually produces fewer, larger initial sorted files.
- Allows larger individual in-memory sorts.
- Can reduce intermediate merge passes and intermediate disk I/O.
- Can allow a higher effective maximum files per merge or larger merge buffers.

It does not create more workers, and it does not substantially change the serialized bytes written by the initial spill: every Record still has to be written once.

### `--workers`

Increasing workers:

- Allows more independent in-memory sorts and sorted file writes to overlap.
- Increases channel capacity because `Q = W`.
- Reserves more writer buffers.
- Increases the RecordBatch-slot divisor.
- Therefore reduces RecordBatch allowance at a fixed memory budget and can create more initial sorted files.

More workers can improve CPU throughput, but they can also increase merge work and compete for disk bandwidth. They do not parallelize input parsing, an individual `List.Sort`, intermediate merges, priority-queue operations, or final output.

### `--max-files-per-merge`

Increasing the effective MaxFilesPerMerge:

- Opens more sorted file readers and file handles.
- Holds more current Records.
- Increases aggregate merge-buffer requirements.
- Increases priority-queue comparison cost to approximately `O(log F)` per written Record.
- Usually reduces merge passes and intermediate read/write volume.

Decreasing MaxFilesPerMerge reduces simultaneous readers but usually increases merge depth and disk I/O. For fixed memory, fewer readers can each receive a larger buffer, up to `FileBuffer.SizeBytes`.

Merging remains sequential for every MaxFilesPerMerge value.

### Temporary and output paths

`--temp-directory` controls where initial and intermediate binary sorted files are written, read, and deleted. The output path controls final staging and publication.

These options do not change sorted file count or merge depth directly, but device bandwidth and whether input, temporary files, and output share a drive can substantially affect elapsed time.

A sensible starting point is the default 256 MiB memory budget, at most four workers, and MaxFilesPerMerge set to 128. Change one setting at a time and benchmark representative input rather than assuming that more workers or a higher limit always improves throughput.

## 11. Concrete example: five initial sorted files and two intermediate merge passes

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

Execute:

```powershell
Sorter --input .\input.txt --output .\sorted.txt `
  --memory 200208 --workers 2 --temp-directory . --max-files-per-merge 2
```

Every Record has eight UTF-16 code units in `OriginalContent` and five in `Text`:

```text
E = 128 + 2 * (8 + 5) = 154 estimated bytes
```

For `M = 200,208` and `W = 2`:

```text
reserved I/O = (2 + 1) * 65,536 = 196,608
RecordBatch slots  = 2 + 2 + 2 = 6
A            = (200,208 - 196,608) / 6 = 600
```

Two Records fit, but three do not:

```text
256 + 2 * 154 = 564 <= 600
256 + 3 * 154 = 718 > 600
```

The five initial sorted files are therefore:

| SortedFile | Input Records | SortedFile contents |
| --- | --- | --- |
| 0 | `9. mango`, `5. apple` | `5. apple`, `9. mango` |
| 1 | `8. delta`, `3. apple` | `3. apple`, `8. delta` |
| 2 | `7. zebra`, `1. apple` | `1. apple`, `7. zebra` |
| 3 | `6. mango`, `4. delta` | `4. delta`, `6. mango` |
| 4 | `0. delta`, `2. apple` | `2. apple`, `0. delta` |

The two workers can process these in any order.

With maximum files per merge 2, the merge shape is:

```text
5 initial sorted files
  -> pass 0: merge two pairs; carry one singleton
3 sorted files
  -> pass 1: merge one pair; carry one singleton
2 sorted files
  -> final merge
1 sorted text output
```

The exact sorted file pairing can vary because sorted file paths are collected concurrently, but the shape and final ordering are fixed.

### Priority-queue microtrace

Suppose one merge receives sorted file 0 and sorted file 1. Their initial current Records are:

```text
5. apple <- sorted file 0
3. apple <- sorted file 1
```

The merge proceeds as follows:

1. Write `3. apple`; advance sorted file 1 and enqueue `8. delta`.
2. Write `5. apple`; advance sorted file 0 and enqueue `9. mango`.
3. Write `8. delta`; sorted file 1 reaches EOF and is closed and deleted.
4. Write `9. mango`; sorted file 0 reaches EOF and is closed and deleted.

That merged sorted file contains:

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

serialized sorted file estimate =
    SerializedTextCopies * I
    + maximum Records * SortedFileFormat.SerializedRecordOverheadBytes

temporary estimate =
    TemporarySortedFileCopies * serialized sorted file estimate
```

Current values include:

- `MinimumEncodedRecordBytes` = 4.
- `SerializedTextCopies` = 2.
- `TemporarySortedFileCopies` = 2.
- Serialized per-Record overhead = one marker byte + eight number bytes + two maximum five-byte length prefixes = 19 bytes.

The output estimate includes one final terminator byte. Requirements are combined when temporary and output paths share a drive and checked separately otherwise.

This is a conservative free-space preflight, not a total disk-I/O calculation and not a guarantee against later disk-full errors. Multi-pass merging can read and write more cumulative bytes, while deleting exhausted sorted files reduces concurrent storage over time.

## 13. Current implementation trade-offs

The implementation deliberately favors clarity and correctness:

- Text input is read byte-by-byte through a buffered stream with a per-Record `MemoryStream`. Block-based newline scanning could reduce CPU overhead but would add buffer-boundary complexity.
- Binary sorted files retain both `Text` and `OriginalContent`. This simplifies merging but increases memory estimates and disk I/O.
- Workers use asynchronous channel coordination around synchronous CPU and file operations. This is straightforward bounded parallelism, not a fully asynchronous I/O pipeline.
- Singleton merge groups are carried forward instead of rewritten, avoiding unnecessary I/O.
- Initial sorted-file-path order is not deterministic. Tests verify ordering and the exact Record multiset rather than relying on sorted file grouping or stable equal-key order.

These are candidates for measurement-driven optimization, not prerequisites for understanding or using the algorithm.
