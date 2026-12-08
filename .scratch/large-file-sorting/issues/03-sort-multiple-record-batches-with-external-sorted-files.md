# 03: Sort multiple RecordBatches with external SortedFiles

**What to build:** Extend the Sorter so a user can sort an input larger than the available RecordBatch budget. The Sorter sequentially creates binary SortedFiles and merges them through a priority queue into one correct output while preserving the input and bounding temporary resources.

**Blocked by:** 01: Sort small files through the Sorter CLI

**Status:** resolved

- [x] The Sorter accepts optional `--memory` and `--temp-directory` options, validates them, defaults memory to 256 MB, and uses a unique working directory beneath the selected temporary parent.
- [x] Input is read sequentially into bounded RecordBatches of complete Records; the implementation never loads the complete input into an all-lines collection, string, or byte array.
- [x] RecordBatch limits use conservative managed-memory estimates that include Record, string, object, collection, and buffer overhead rather than only original input bytes.
- [x] Each full RecordBatch is sorted with the established composite comparer and written as an independent length-delimited binary SortedFile.
- [x] The binary representation preserves the parsed keys and original Record content needed for merging and exact output preservation without delimiter escaping.
- [x] A priority queue holds at most one current Record per open SortedFile and repeatedly writes the smallest current Record, advancing only its source sorted file.
- [x] Every merge comparison uses the same ordinal string and ascending numeric comparer as RecordBatch sorting.
- [x] Output remains UTF-8 without a byte-order mark, preserves original Record content, uses LF, and passes both ordering and exact Record-multiset verification across RecordBatch boundaries.
- [x] Inputs fitting in one RecordBatch retain all Ticket 01 behavior, and multi-RecordBatch inputs add no change to parsing, malformed-input handling, or duplicate semantics.
- [x] A single Record exceeding the supported RecordBatch allowance fails clearly rather than triggering uncontrolled allocation.
- [x] Temporary sorted files and working directories are cleaned after success and failure, the input remains untouched, and incomplete output is never published.
- [x] Console-level tests use deliberately small memory limits to force multiple RecordBatches and SortedFiles without requiring a large physical test file.
- [x] Tests cover records straddling RecordBatch boundaries, already sorted and reverse-sorted multi-RecordBatch inputs, Unicode and multibyte text, duplicate keys across different sorted files, and an unterminated final input Record.
- [x] Sequential external sorting is fully correct before bounded parallel RecordBatch sorting is introduced.
