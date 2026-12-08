# External sorting terminology and walkthrough

This document explains the Sorter in plain language. Record rules and sorting algorithms live in `LargeFileSorting.Application`; file readers, writers, and staged output live in `LargeFileSorting.Infrastructure`. For exact memory formulas and class-level details, see the [external sorting implementation guide](external-sorting-implementation.md).

## 1. The shortest mental model

The Sorter cannot hold the whole input in memory, so it performs three broad operations:

```text
1. Read some Records into memory, sort them, and write a sorted temporary file.
2. Repeat until the original input has been consumed.
3. Merge the sorted temporary files into one sorted output.
```

The temporary files are called **Sorted Runs**. They are always sorted before they are written.

## 2. Essential terminology

| Term | In this implementation | Where it exists |
| --- | --- | --- |
| **Record** | One parsed `<number>. <text>` line | Read from text, held in memory, stored in binary runs, written to output |
| **Chunk** | A bounded group of Records waiting for its initial sort | Memory only |
| **Sorted Run** | A sequence of already-sorted Records | A binary file on disk |
| **Initial Sorted Run** | A Sorted Run produced directly from one Chunk | Binary file on disk |
| **Intermediate Sorted Run** | A larger Sorted Run produced by merging smaller Sorted Runs | Binary file on disk |
| **Record head** | The current first unread Record of one open Sorted Run | Memory |
| **Fan-in** | Maximum number of Sorted Runs opened and merged at once | A resource setting, not data |
| **Merge level** | One stage that reduces the number of Sorted Runs by merging groups | A step in the merge hierarchy |
| **Buffer** | A reusable byte array used for file I/O | Memory |
| **Worker** | A task that sorts Chunks and writes initial Sorted Runs | Concurrent execution, not data |
| **Run-writer** | An `ISortedRunWriter` used by one worker, implemented by Infrastructure's `SortedRunWriter` | An object, not a thread |
| **Emit** | Write the next Record to the result currently being built and advance its source | An operation, not an event |

The most important distinction is:

> A Chunk is in memory. A Sorted Run is a file on disk.

In conversation, “run” is only shorthand for **Sorted Run**. It does not mean an in-memory Chunk.

## 3. What is a merge level?

Suppose initial sorting creates five Sorted Runs and fan-in is 2. Only two runs can be merged at once:

```text
Initial Sorted Runs: R0, R1, R2, R3, R4
```

The first intermediate merge level produces:

```text
Level 0:
  R0 + R1 -> M0
  R2 + R3 -> M1
  R4      -> carried forward unchanged

Remaining runs: M0, M1, R4
```

There are still three runs, which is more than fan-in 2, so another intermediate level is required:

```text
Level 1:
  M0 + M1 -> M2
  R4      -> carried forward unchanged

Remaining runs: M2, R4
```

Now only two runs remain, so the final merge can produce the requested output:

```text
Final merge:
  M2 + R4 -> sorted output
```

Therefore:

- Initial run creation is not a merge level.
- This example has two intermediate merge levels.
- The final merge is the last pass, not another intermediate run.
- A merge level merges already-sorted runs; it does not sort their contents again from scratch.

If the initial run count is already less than or equal to fan-in, no intermediate Sorted Runs are needed.

## 4. What does “emit A” mean?

“Emit A” means:

1. Select Record A as the next Record in sorted order.
2. Write it to the destination currently being produced.
3. Advance the Sorted Run that supplied A.

The destination depends on the phase:

| Phase | Destination of an emitted Record |
| --- | --- |
| Intermediate merge | A new intermediate binary Sorted Run |
| Final merge | The staged UTF-8 text output file |

“Emit” does not mean sending an event or publishing the whole file. The final output is published only after the complete merge succeeds.

## 5. Why is the original text file read sequentially?

The main reason is that Records are variable-length lines.

Given an arbitrary byte range such as bytes 1,000,000–2,000,000, the Sorter cannot know immediately:

- Whether the range starts in the middle of a line.
- Where the first complete line ends.
- Whether a byte belongs to a multibyte UTF-8 character.
- Which logical input line number a malformed Record belongs to.

Parallel range readers would need to coordinate newline boundaries, BOM handling, UTF-8 validation, line numbering, and balanced work distribution. That is possible, but it adds complexity and may not improve performance when one storage device is already saturated.

Sequential reading provides:

- One pass over the original input.
- Natural Record boundaries.
- Efficient sequential disk access.
- Simple memory accounting and error reporting.
- A straightforward bounded channel that applies backpressure.

The expensive independent sorts happen in parallel later, where parallelism is much simpler:

```text
One sequential reader
  -> many independent in-memory Chunk sorts in parallel
```

Parallelizing the original text scan is a possible measurement-driven optimization, not a requirement for external sorting.

## 6. Who reads the input, and what is its resource share?

There is one input producer, separate from the sorting workers. It owns:

- One buffered input `FileStream`.
- One `RecordReader` for decoding and parsing Records.
- The Chunk currently being filled.

The phrase “input-side share of resources” referred to this producer’s input buffer and current Record-reading allocations. It was not referring to a special input worker.

For `W` sorting workers, initial run creation reserves:

```text
(W + 1) * FileBuffer.SizeBytes
```

That is:

- One 64 KiB input buffer for the producer.
- One 64 KiB initial run-writer buffer per sorting worker.

Chunk memory is calculated separately after those I/O buffers are reserved.

## 7. What is a run-writer?

A run-writer is a `SortedRunWriter` object. It is not a worker or thread.

For each Chunk, a worker performs these steps in order:

```text
1. Sort the Chunk in memory.
2. Create one SortedRunWriter for a new binary file.
3. Write every sorted Record through that writer.
4. Dispose the writer, closing the file.
```

Each worker uses a different file and writer. Workers never write to the same run simultaneously.

One writer handles many Records in one run; a new writer is not created for every Record.

## 8. Why are intermediate Sorted Runs necessary?

They exist because opening every initial run at once could exceed:

- The configured memory budget.
- Available file handles.
- The requested fan-in.

For example, 1,000 initial runs with fan-in 100 cannot all participate in one merge. The Sorter merges groups into larger runs until at most 100 remain:

```text
1,000 runs -> 100 runs -> 10 runs -> final output
```

Intermediate runs therefore reduce the number of open inputs required by later merges.

If all initial runs fit within the effective fan-in, the Sorter skips intermediate merging and performs only the final merge.

## 9. Is a merge input buffer small because only one Record is read?

No. Those are separate concerns.

### The buffer

A merge input buffer is a reusable byte array owned by a `FileStream`. It is used for the entire lifetime of that reader:

```text
Open run -> read many bytes over time through the same buffer -> close run
```

Its size does not mean “one Record” and does not have to equal the Record length.

### The current Record head

`SortedRunReader.Read()` deserializes one logical Record at a time. The resulting Record object becomes that run’s current head in the priority queue.

A buffered file read may fetch bytes belonging to several Records from the operating system, but the application still parses and returns only the next Record requested by the merger.

The buffer is kept small because many runs can be open simultaneously. The priority queue is kept small because it contains only one head per run.

## 10. How does the reader know where one binary Record ends?

Text input uses LF or CRLF line endings, but binary Sorted Runs do not use newline delimiters. They use an explicit binary layout:

```text
1-byte Record marker
8-byte number
length prefix + exact UTF-8 bytes for Text
length prefix + exact UTF-8 bytes for OriginalContent
```

`BinaryReader.ReadString()` understands the length-prefixed string format written by `BinaryWriter.Write(string)`:

1. Read the encoded string length.
2. Read exactly that many bytes.
3. Decode those bytes as UTF-8.

After reading the marker, number, and two strings, the reader is positioned exactly at the next Record’s marker.

This is how the merger advances one Record without scanning for newline characters or loading the whole run.

A clean EOF before the next marker means the run is exhausted. An incomplete marker, number, length, or string indicates a damaged temporary run and fails the sort.

## 11. Buffers, Record heads, and files are different things

Consider one open Sorted Run:

```text
Disk
  Sorted Run file containing thousands of binary Records
        │
        │ operating-system reads
        ▼
Memory
  Reusable input buffer containing some bytes
        │
        │ SortedRunReader.Read()
        ▼
  One parsed Record head used by the priority queue
```

- The file can be very large.
- The buffer is a small reusable byte array.
- The Record head is one parsed Record.
- The priority queue holds one head per open run, not the buffer and not the whole run.

## 12. End-to-end example

Suppose each Chunk holds two Records and the original input is:

```text
32. Cherry
2. Banana
415. Apple
1. Apple
8. Cherry
3. Banana
```

### Initial run creation

```text
Chunk 0: 32. Cherry, 2. Banana
  sort -> 2. Banana, 32. Cherry
  write -> Sorted Run 0

Chunk 1: 415. Apple, 1. Apple
  sort -> 1. Apple, 415. Apple
  write -> Sorted Run 1

Chunk 2: 8. Cherry, 3. Banana
  sort -> 3. Banana, 8. Cherry
  write -> Sorted Run 2
```

Different Chunks can be sorted and written by different workers in parallel.

### Intermediate merge with fan-in 2

Merge runs 0 and 1:

```text
Run 0: 2. Banana, 32. Cherry
Run 1: 1. Apple, 415. Apple

Intermediate Run M0:
  1. Apple
  415. Apple
  2. Banana
  32. Cherry
```

Run 2 is carried forward without being rewritten.

### Final merge

The remaining runs are:

```text
M0:    1. Apple, 415. Apple, 2. Banana, 32. Cherry
Run 2: 3. Banana, 8. Cherry
```

Initially, the Record heads are `1. Apple` and `3. Banana`.

The final merge emits:

1. `1. Apple` from M0; M0 advances to `415. Apple`.
2. `415. Apple` from M0; M0 advances to `2. Banana`.
3. `2. Banana` from M0; M0 advances to `32. Cherry`.
4. `3. Banana` from Run 2; Run 2 advances to `8. Cherry`.
5. `8. Cherry` from Run 2; Run 2 becomes exhausted and is closed and deleted.
6. `32. Cherry` from M0; M0 becomes exhausted and is closed and deleted.

The staged output is now complete and can be published as:

```text
1. Apple
415. Apple
2. Banana
3. Banana
8. Cherry
32. Cherry
```

## 13. The options in plain language

| Option | What it controls | Main trade-off |
| --- | --- | --- |
| `--memory` | Approximate Chunk and merge memory budget | More RAM can mean larger Chunks, fewer runs, and fewer merge levels |
| `--workers` | Number of independent Chunk-sorting/run-writing workers | More CPU parallelism, but more buffers and smaller Chunks at fixed memory |
| `--merge-fan-in` | Maximum number of runs merged simultaneously | Fewer merge levels, but more readers, Record heads, buffers, and file handles |
| `--temp-directory` | Where initial and intermediate binary runs live | Device capacity and bandwidth affect reliability and speed |

There is no single CPU-versus-disk switch. These settings interact, so change and measure them together using representative input.
