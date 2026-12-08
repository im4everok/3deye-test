# External sorting terminology and walkthrough

This document explains the Sorter in plain language. Record rules and sorting algorithms live in `LargeFileSorting.Application`; file readers, writers, and staged output live in `LargeFileSorting.Infrastructure`. For exact memory formulas and class-level details, see the [external sorting implementation guide](external-sorting-implementation.md).

## 1. The shortest mental model

The Sorter cannot hold the whole input in memory, so it performs three broad operations:

```text
1. Read some Records into memory, sort them, and write a sorted temporary file.
2. Repeat until the original input has been consumed.
3. Merge the sorted temporary files into one sorted output.
```

The temporary files are called **SortedFiles**. They are always sorted before they are written.

## 2. Essential terminology

| Term | In this implementation | Where it exists |
| --- | --- | --- |
| **Record** | One parsed `<number>. <text>` line | Read from text, held in memory, stored in binary sorted files, written to output |
| **RecordBatch** | A bounded group of Records waiting for its initial sort | Memory only |
| **SortedFile** | A sequence of already-sorted Records | A binary file on disk |
| **InitialSortedFile** | A SortedFile produced directly from one RecordBatch | Binary file on disk |
| **IntermediateSortedFile** | A larger SortedFile produced by merging smaller SortedFiles | Binary file on disk |
| **CurrentRecord** | The current first unread Record of one open SortedFile | Memory |
| **MaxFilesPerMerge** | Maximum number of SortedFiles opened and merged at once | A resource setting, not data |
| **MergePass** | One stage that reduces the number of SortedFiles by merging groups | A step in the merge hierarchy |
| **Buffer** | A reusable byte array used for file I/O | Memory |
| **Worker** | A task that sorts RecordBatches and writes initial SortedFiles | Concurrent execution, not data |
| **SortedFileWriter** | An `ISortedFileWriter` used by one worker, implemented by Infrastructure's `SortedFileWriter` | An object, not a thread |
| **Write** | Write the next Record to the result currently being built and advance its source | An operation |

The most important distinction is:

> A RecordBatch is in memory. A SortedFile is a file on disk.

A **SortedFile** is always a file on disk, never an in-memory **RecordBatch**.

## 3. What is a merge pass?

Suppose initial sorting creates five SortedFiles and maximum files per merge is 2. Only two sorted files can be merged at once:

```text
Initial SortedFiles: R0, R1, R2, R3, R4
```

The first intermediate merge pass produces:

```text
Pass 0:
  R0 + R1 -> M0
  R2 + R3 -> M1
  R4      -> carried forward unchanged

Remaining sorted files: M0, M1, R4
```

There are still three sorted files, which exceeds the maximum of two files per merge, so another intermediate merge pass is required:

```text
Pass 1:
  M0 + M1 -> M2
  R4      -> carried forward unchanged

Remaining sorted files: M2, R4
```

Now only two sorted files remain, so the final merge can produce the requested output:

```text
Final merge:
  M2 + R4 -> sorted output
```

Therefore:

- Initial sorted file creation is not a merge pass.
- This example has two intermediate merge passes.
- The final merge is the last pass, not another intermediate sorted file.
- A merge pass merges already-sorted sorted files; it does not sort their contents again from scratch.

If the initial sorted file count is already within MaxFilesPerMerge, no intermediate SortedFiles are needed.

## 4. What does “write A” mean?

“Write A” means:

1. Select Record A as the next Record in sorted order.
2. Write it to the destination currently being produced.
3. Advance the SortedFile that supplied A.

The destination depends on the phase:

| Phase | Destination of a written Record |
| --- | --- |
| Intermediate merge | A new intermediate binary SortedFile |
| Final merge | The staged UTF-8 text output file |

Writing one Record does not publish the whole file. The final output is published only after the complete merge succeeds.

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
  -> many independent in-memory RecordBatch sorts in parallel
```

Parallelizing the original text scan is a possible measurement-driven optimization, not a requirement for external sorting.

## 6. Who reads the input, and what is its resource share?

There is one input producer, separate from the sorting workers. It owns:

- One buffered input `FileStream`.
- One `RecordReader` for decoding and parsing Records.
- The RecordBatch currently being filled.

The phrase “input-side share of resources” referred to this producer’s input buffer and current Record-reading allocations. It was not referring to a special input worker.

For `W` sorting workers, initial sorted file creation reserves:

```text
(W + 1) * FileBuffer.SizeBytes
```

That is:

- One 64 KiB input buffer for the producer.
- One 64 KiB initial sorted-file writer buffer per sorting worker.

RecordBatch memory is calculated separately after those I/O buffers are reserved.

## 7. What is a SortedFileWriter?

A `SortedFileWriter` is an object, not a worker or thread.

For each RecordBatch, a worker performs these steps in order:

```text
1. Sort the RecordBatch in memory.
2. Create one SortedFileWriter for a new binary file.
3. Write every sorted Record through that writer.
4. Dispose the writer, closing the file.
```

Each worker uses a different file and writer. Workers never write to the same sorted file simultaneously.

One writer handles many Records in one sorted file; a new writer is not created for every Record.

## 8. Why are intermediate SortedFiles necessary?

They exist because opening every initial sorted file at once could exceed:

- The configured memory budget.
- Available file handles.
- The requested maximum files per merge.

For example, 1,000 initial sorted files with MaxFilesPerMerge set to 100 cannot all participate in one merge. The Sorter merges groups into larger sorted files until at most 100 remain:

```text
1,000 sorted files -> 100 sorted files -> 10 sorted files -> final output
```

Intermediate sorted files therefore reduce the number of open inputs required by later merges.

If all initial sorted files fit within the effective maximum files per merge, the Sorter skips intermediate merging and performs only the final merge.

## 9. Is a merge input buffer small because only one Record is read?

No. Those are separate concerns.

### The buffer

A merge input buffer is a reusable byte array owned by a `FileStream`. It is used for the entire lifetime of that reader:

```text
Open sorted file -> read many bytes over time through the same buffer -> close sorted file
```

Its size does not mean “one Record” and does not have to equal the Record length.

### The CurrentRecord

`SortedFileReader.Read()` deserializes one logical Record at a time. The resulting Record object becomes that sorted file’s current Record in the priority queue.

A buffered file read may fetch bytes belonging to several Records from the operating system, but the application still parses and returns only the next Record requested by the merger.

The buffer is kept small because many sorted files can be open simultaneously. The priority queue is kept small because it contains only one current Record per sorted file.

## 10. How does the reader know where one binary Record ends?

Text input uses LF or CRLF line endings, but binary SortedFiles do not use newline delimiters. They use an explicit binary layout:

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

This is how the merger advances one Record without scanning for newline characters or loading the whole sorted file.

A clean EOF before the next marker means the sorted file is exhausted. An incomplete marker, number, length, or string indicates a damaged temporary sorted file and fails the sort.

## 11. Buffers, current Records, and files are different things

Consider one open SortedFile:

```text
Disk
  SortedFile containing thousands of binary Records
        │
        │ operating-system reads
        ▼
Memory
  Reusable input buffer containing some bytes
        │
        │ SortedFileReader.Read()
        ▼
  One parsed CurrentRecord used by the priority queue
```

- The file can be very large.
- The buffer is a small reusable byte array.
- The CurrentRecord is one parsed Record.
- The priority queue holds one current Record per open sorted file, not the buffer and not the whole sorted file.

## 12. End-to-end example

Suppose each RecordBatch holds two Records and the original input is:

```text
32. Cherry
2. Banana
415. Apple
1. Apple
8. Cherry
3. Banana
```

### Initial sorted file creation

```text
RecordBatch 0: 32. Cherry, 2. Banana
  sort -> 2. Banana, 32. Cherry
  write -> SortedFile 0

RecordBatch 1: 415. Apple, 1. Apple
  sort -> 1. Apple, 415. Apple
  write -> SortedFile 1

RecordBatch 2: 8. Cherry, 3. Banana
  sort -> 3. Banana, 8. Cherry
  write -> SortedFile 2
```

Different RecordBatches can be sorted and written by different workers in parallel.

### Intermediate merge with MaxFilesPerMerge set to 2

Merge sorted files 0 and 1:

```text
Sorted file 0: 2. Banana, 32. Cherry
Sorted file 1: 1. Apple, 415. Apple

Intermediate Sorted file M0:
  1. Apple
  415. Apple
  2. Banana
  32. Cherry
```

Sorted file 2 is carried forward without being rewritten.

### Final merge

The remaining sorted files are:

```text
M0:    1. Apple, 415. Apple, 2. Banana, 32. Cherry
Sorted file 2: 3. Banana, 8. Cherry
```

Initially, the current Records are `1. Apple` and `3. Banana`.

The final merge writes:

1. `1. Apple` from M0; M0 advances to `415. Apple`.
2. `415. Apple` from M0; M0 advances to `2. Banana`.
3. `2. Banana` from M0; M0 advances to `32. Cherry`.
4. `3. Banana` from Sorted file 2; Sorted file 2 advances to `8. Cherry`.
5. `8. Cherry` from Sorted file 2; Sorted file 2 becomes exhausted and is closed and deleted.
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
| `--memory` | Approximate RecordBatch and merge memory budget | More RAM can mean larger RecordBatches, fewer sorted files, and fewer merge passes |
| `--workers` | Number of independent RecordBatch-sorting/sorted-file writing workers | More CPU parallelism, but more buffers and smaller RecordBatches at fixed memory |
| `--max-files-per-merge` | Maximum number of sorted files merged simultaneously | Fewer merge passes, but more readers, current Records, buffers, and file handles |
| `--temp-directory` | Where initial and intermediate binary sorted files live | Device capacity and bandwidth affect reliability and speed |

There is no single CPU-versus-disk switch. These settings interact, so change and measure them together using representative input.
