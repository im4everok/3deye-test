# 06: Complete operational safety and end-to-end documentation

**What to build:** Finish the user-facing solution by validating storage requirements, making output publication and failure cleanup reliable, documenting every operational assumption, and verifying the complete Generator-to-Sorter workflow against the specification.

**Blocked by:** 02: Generate reproducible bounded test files; 04: Sort Chunks through a bounded parallel pipeline; 05: Bound merge fan-in and reclaim Sorted Runs

**Status:** ready-for-agent

- [ ] Temporary and output free-space validation uses input size and conservative serialization estimates, accounts for the selected drives, and clearly reports likely insufficient storage without claiming to prevent every later disk-full condition.
- [ ] Disk-full and other induced I/O failures return nonzero exit codes with actionable diagnostics, preserve original inputs and existing outputs, and clean temporary resources wherever the platform permits.
- [ ] Final sorted output is written through a staging file in the destination location and published only after complete success, with existing-output protection retained through publication.
- [ ] Generation and sorting failures never leave a partial file at the requested output path, and temporary working directories are removed after success or failure.
- [ ] End-to-end tests generate seeded input, sort it through both public console interfaces, and verify maximum generation size, duplicate handling, final ordering, original Record-multiset preservation, and LF output.
- [ ] The complete workflow is verified with one and multiple workers and with small memory and fan-in settings that force multiple Chunks and merge levels.
- [ ] Documentation provides exact Generator and Sorter commands, every option and default, byte-based size and memory units, seed behavior, exit behavior, and temporary-directory configuration.
- [ ] Documentation defines Record syntax, accepted optional delimiter space, strict UTF-8 behavior, non-negative `long` limits, ordinal case-sensitive comparison, numeric tie-breaking, non-stable equal-key ties, and original Record-content preservation.
- [ ] Documentation states the maximum-size generation guarantee, pair-level underfill, tiny-target rejection, malformed-input abortion, and overwrite protection.
- [ ] Documentation explains that the memory setting is an approximate Chunk-data budget rather than an exact process-wide limit and gives practical memory, worker, and fan-in guidance without promising that more parallelism is always faster.
- [ ] Documentation explains the conservative additional-disk budget as actual temporary-run bytes plus final output bytes and qualifies the effect of deleting exhausted runs.
- [ ] Normal automated tests require neither a real 100 GB file nor performance benchmarking; any benchmark or performance instructions are optional and separate from correctness tests.
- [ ] The complete specification is reviewed for coverage without introducing excluded APIs, memory mapping, range partitioning, compression, in-place sorting, or unnecessary abstractions.
