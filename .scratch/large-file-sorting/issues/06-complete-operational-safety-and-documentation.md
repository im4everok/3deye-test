# 06: Complete operational safety and end-to-end documentation

**What to build:** Finish the user-facing solution by validating storage requirements, making output publication and failure cleanup reliable, documenting every operational assumption, and verifying the complete Generator-to-Sorter workflow against the specification.

**Blocked by:** 02: Generate reproducible bounded test files; 04: Sort RecordBatches through a bounded parallel pipeline; 05: Bound MaxFilesPerMerge and reclaim SortedFiles

**Status:** resolved

- [x] Temporary and output free-space validation uses input size and conservative serialization estimates, accounts for the selected drives, and clearly reports likely insufficient storage without claiming to prevent every later disk-full condition.
- [x] Disk-full and other induced I/O failures return nonzero exit codes with actionable diagnostics, preserve original inputs and existing outputs, and clean temporary resources wherever the platform permits.
- [x] Final sorted output is written through a staging file in the destination location and published only after complete success, with existing-output protection retained through publication.
- [x] Generation and sorting failures never leave a partial file at the requested output path, and temporary working directories are removed after success or failure.
- [x] End-to-end tests generate seeded input, sort it through both public console interfaces, and verify maximum generation size, duplicate handling, final ordering, original Record-multiset preservation, and LF output.
- [x] The complete workflow is verified with one and multiple workers and with small memory and maximum files per merge settings that force multiple RecordBatches and merge passes.
- [x] Documentation provides exact Generator and Sorter commands, every option and default, byte-based size and memory units, seed behavior, exit behavior, and temporary-directory configuration.
- [x] Documentation defines Record syntax, accepted optional delimiter space, strict UTF-8 behavior, non-negative `long` limits, ordinal case-sensitive comparison, numeric tie-breaking, non-stable equal-key ties, and original Record-content preservation.
- [x] Documentation states the maximum-size generation guarantee, pair-level underfill, tiny-target rejection, malformed-input abortion, and overwrite protection.
- [x] Documentation explains that the memory setting is an approximate RecordBatch-data budget rather than an exact process-wide limit and gives practical memory, worker, and maximum files per merge guidance without promising that more parallelism is always faster.
- [x] Documentation explains the conservative additional-disk budget as actual temporary sorted-file bytes plus final output bytes and qualifies the effect of deleting exhausted sorted files.
- [x] Normal automated tests require neither a real 100 GB file nor performance benchmarking; any benchmark or performance instructions are optional and separate from correctness tests.
- [x] The complete specification is reviewed for coverage without introducing excluded APIs, memory mapping, range partitioning, compression, in-place sorting, or unnecessary abstractions.
