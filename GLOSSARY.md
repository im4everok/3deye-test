# Large File Sorting

This context covers generating number-and-text Records and ordering arbitrarily large Record collections through bounded external sorting.

## Code map

- `Application/Records` defines Record rules; `Infrastructure/Records` reads them from UTF-8 files.
- `Application/Generation` creates duplicate pairs; `Infrastructure/Generation` stages and publishes their text output.
- `Application/Sorting` owns Chunks, Sorted Run creation and merging decisions; `Infrastructure/Sorting` owns their concrete file formats and I/O.
- `Generator` and `Sorter` are the command-line entry points.

## Language

**Record**:
A single number-and-text value that is the indivisible unit of generation, parsing, comparison, and output.
_Avoid_: Entry, line item

**Chunk**:
A bounded group of **Records** collected for one initial ordering operation.
_Avoid_: Batch, part, piece

**Sorted Run**:
An ordered sequence of **Records** produced from a **Chunk** or by combining other **Sorted Runs**.
_Avoid_: Run alone, sorted Chunk, temporary file

**Record Head**:
The first **Record** in a **Sorted Run** that has not yet been emitted into the current merged result.
_Avoid_: File header, first Record

**Emit**:
Produce the next **Record** into the result currently being built and advance its source.
_Avoid_: Send, publish, dequeue alone

**Fan-in**:
The maximum number of **Sorted Runs** that may be combined in one merge operation.
_Avoid_: Worker count, Chunk size

**Merge Level**:
One stage that combines groups of **Sorted Runs** into fewer, longer **Sorted Runs** at the configured **Fan-in**.
_Avoid_: Pass alone, recursion depth

**Intermediate Sorted Run**:
A **Sorted Run** produced at a **Merge Level** that requires a later merge before the final result is complete.
_Avoid_: Intermediate Chunk, unsorted run
