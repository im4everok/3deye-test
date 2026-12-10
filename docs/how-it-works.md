# How the Sorter works

The Sorter is a classic **external merge sort**: the input is larger than memory, so it is sorted in memory-sized pieces that are written to disk and then merged.

```text
input.txt ──► read RecordBatches ──► N workers: sort + write ──► sorted-000001.bin ─┐
              (one reader)            (Parallel.ForEach)         sorted-000002.bin ─┼─► k-way merge ──► output.txt
                                                                 ...                ─┘   (priority queue)
```

## Phase 1: create sorted files (`SortedFileCreator`)

1. `RecordReader` reads the input sequentially in 64 KiB chunks, finds line ends, decodes strict UTF-8 and parses each line into a `Record`.
2. `ReadBatches` groups Records into a `RecordBatch` until its estimated memory reaches `memory / workers`.
3. `Parallel.ForEach` pulls batches from that single reader and gives each worker one batch at a time (`EnumerablePartitionerOptions.NoBuffering`). The worker sorts its batch with `List.Sort` and writes it to its own binary SortedFile.

Why this is safe and bounded:

- Only one thread reads the input at a time, because the partitioner locks the shared enumerator.
- Each worker holds exactly one batch, so at most `workers` batches exist at once. That is why the capacity is simply `memory / workers`.
- If any worker or the reader throws, `Parallel.ForEach` stops scheduling work and disposes the enumerator, which closes the input. The first error is rethrown.
- Workers never share a file: each batch gets a unique number from `Interlocked.Increment`.

## Phase 2: merge (`SortedFileMerger`)

A k-way merge keeps one **CurrentRecord** per open SortedFile in a `PriorityQueue`:

```text
dequeue the smallest CurrentRecord ─► write it ─► read the next Record from the same file ─► enqueue it
```

When a file has no more Records its reader is disposed. SortedFiles are opened with `FileOptions.DeleteOnClose`, so a file disappears as soon as it has been merged, and also when anything fails.

If there are more SortedFiles than `--max-files-per-merge`, they are merged in groups into larger SortedFiles (`merged-*.bin`) until a single final merge into the output is possible:

```text
6 000 files ─(groups of 128)─► 47 files ─(final merge)─► output.txt
```

## Records and ordering

- A `Record` stores its original line once (`Content`), its parsed `Number`, and `TextStart`, the index where the text begins. `Text` is a span over `Content`, so text is never copied.
- `Record.CompareTo` compares `Text` ordinally (case-sensitive, culture-independent), then `Number`. The same comparison is used for in-memory sorting and every merge.
- A SortedFile stores `Number`, `TextStart` and `Content` per Record, so merging never re-parses text.

## Output safety

- `StagedOutputFile` refuses existing paths, writes to a hidden staging file next to the destination, and renames it only after a complete success. On failure, the staging file is deleted.
- The working directory (`sorter-<guid>`) is removed on success and on failure.

## Memory model

`--memory` limits Record data, which is by far the largest consumer. I/O buffers are fixed and small:

| Phase | Record data | Fixed buffers |
| --- | --- | --- |
| Create sorted files | at most `workers` batches × `memory / workers` | 64 KiB read buffer + 64 KiB writer per worker |
| Merge | one CurrentRecord per open file | 64 KiB per open file + 64 KiB writer |

A batch's estimate per Record is 80 bytes of object overhead (Record object, string header, list slot) plus 2 bytes per UTF-16 character. A single line longer than one batch can hold is rejected with its line number instead of being allocated.

## Disk model

A SortedFile is about the size of the input plus roughly 10 bytes per Record. Plan for about **2× the input** in the temporary directory, because one merge pass may write a new copy while its inputs are being consumed, plus **1× the input** for the output.

## Tuning for ~100 GB

| Setting | Effect |
| --- | --- |
| `--memory` | Bigger batches mean fewer SortedFiles. 256 MiB gives about 6 000 files for 100 GB. 4 GiB gives about 400. |
| `--max-files-per-merge` | If it is at least the SortedFile count, the data is merged in a single pass. Each open file costs 64 KiB. |
| `--workers` | Parallelises the CPU-heavy sorting. Reading and the final merge remain sequential, so returns diminish beyond the core count or disk bandwidth. |
| `--temp-directory` | Put it on a fast drive with free space, ideally separate from the input. |

A reasonable 100 GB command: `--memory 4294967296 --workers 4 --max-files-per-merge 512`. This keeps Record data around 4 GiB, and every Record is written to temporary storage once and merged once.

`--memory` bounds Record data, not the whole process. The .NET garbage collector lets finished batches linger until its next full collection, so the measured process peak is about 2.5× `--memory` (654 MB for the 256 MiB default). For a hard ceiling, set the `DOTNET_GCHeapHardLimit` environment variable: a 352 MB heap limit still completed a 1 GiB sort at the default `--memory`, but about 50% slower.
