# Large File Sorting

This context covers generating number-and-text Records and ordering arbitrarily large Record collections through bounded external sorting.

## Code map

- `LargeFileSorting/Records` defines Record rules and reads Records from UTF-8 files.
- `LargeFileSorting/Generation` creates duplicate pairs.
- `LargeFileSorting/Sorting` creates SortedFiles from the input, merges them, and owns the SortedFile format.
- `LargeFileSorting/Files` stages and publishes output for both applications.
- `Generator` and `Sorter` are the command-line entry points and composition roots.

## Language

**Record**:
A single number-and-text value that is the indivisible unit of generation, parsing, comparison, and output.
_Avoid_: Entry, line item

**RecordBatch**:
A bounded group of **Records** collected for one initial ordering operation.
_Avoid_: Chunk, Batch alone, part, piece

**SortedFile**:
An ordered sequence of **Records** produced from a **RecordBatch** or by combining other **SortedFiles**.
_Avoid_: Sorted Run, Run alone, sorted RecordBatch, temporary file

**CurrentRecord**:
The first **Record** in a **SortedFile** that has not yet been written into the current merged result.
_Avoid_: Record Head, File header, first Record alone

**Write**:
Produce the next **Record** into the result currently being built and advance its source.
_Avoid_: Emit, Send, publish, dequeue alone

**MaxFilesPerMerge**:
The maximum number of **SortedFiles** that may be combined in one merge operation.
_Avoid_: Fan-in, Worker count, RecordBatch size

**MergePass**:
One stage that combines groups of **SortedFiles** into fewer, longer **SortedFiles** at the configured **MaxFilesPerMerge**.
_Avoid_: Merge Level, Pass alone, recursion depth

**IntermediateSortedFile**:
A **SortedFile** produced at a **MergePass** that requires a later merge before the final result is complete.
_Avoid_: Intermediate Chunk, unsorted run
