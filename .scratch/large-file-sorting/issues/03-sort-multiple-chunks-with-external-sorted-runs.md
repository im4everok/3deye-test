# 03: Sort multiple Chunks with external Sorted Runs

**What to build:** Extend the Sorter so a user can sort an input larger than the available Chunk budget. The Sorter sequentially creates binary Sorted Runs and merges them through a priority queue into one correct output while preserving the input and bounding temporary resources.

**Blocked by:** 01: Sort small files through the Sorter CLI

**Status:** ready-for-agent

- [ ] The Sorter accepts optional `--memory` and `--temp-directory` options, validates them, defaults memory to 256 MB, and uses a unique working directory beneath the selected temporary parent.
- [ ] Input is read sequentially into bounded Chunks of complete Records; the implementation never loads the complete input into an all-lines collection, string, or byte array.
- [ ] Chunk limits use conservative managed-memory estimates that include Record, string, object, collection, and buffer overhead rather than only original input bytes.
- [ ] Each full Chunk is sorted with the established composite comparer and written as an independent length-delimited binary Sorted Run.
- [ ] The binary representation preserves the parsed keys and original Record content needed for merging and exact output preservation without delimiter escaping.
- [ ] A priority queue holds at most one current Record per open Sorted Run and repeatedly emits the smallest current Record, advancing only its source run.
- [ ] Every merge comparison uses the same ordinal string and ascending numeric comparer as Chunk sorting.
- [ ] Output remains UTF-8 without a byte-order mark, preserves original Record content, uses LF, and passes both ordering and exact Record-multiset verification across Chunk boundaries.
- [ ] Inputs fitting in one Chunk retain all Ticket 01 behavior, and multi-Chunk inputs add no change to parsing, malformed-input handling, or duplicate semantics.
- [ ] A single Record exceeding the supported Chunk allowance fails clearly rather than triggering uncontrolled allocation.
- [ ] Temporary runs and working directories are cleaned after success and failure, the input remains untouched, and incomplete output is never published.
- [ ] Console-level tests use deliberately small memory limits to force multiple Chunks and Sorted Runs without requiring a large physical test file.
- [ ] Tests cover records straddling Chunk boundaries, already sorted and reverse-sorted multi-Chunk inputs, Unicode and multibyte text, duplicate keys across different runs, and an unterminated final input Record.
- [ ] Sequential external sorting is fully correct before bounded parallel Chunk sorting is introduced.
