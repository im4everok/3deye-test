# 05: Bound MaxFilesPerMerge and reclaim SortedFiles

**What to build:** Allow users to bound the number of SortedFiles merged at once. When more sorted files exist, the Sorter creates larger intermediate sorted files through additional merge passes, deletes exhausted inputs, and still produces exactly one correct final output without exhausting handles or merge buffers.

**Blocked by:** 03: Sort multiple RecordBatches with external SortedFiles

**Status:** resolved

- [x] The Sorter accepts and validates optional `--max-files-per-merge`, defaults it to 128, and rejects values that cannot perform a merge.
- [x] No merge pass opens more than the configured number of input sorted files, and each open sorted file has a bounded reader and buffer.
- [x] Merge buffer memory is included in resource validation and configuration so a high MaxFilesPerMerge cannot silently bypass the memory budget.
- [x] When the number of sorted files exceeds the maximum files per merge, groups are merged into larger intermediate SortedFiles until one final pass can publish the sorted output.
- [x] Intermediate sorted files use the same binary representation, original Record preservation, and composite comparer as initial sorted files.
- [x] Each exhausted input sorted file is closed and deleted promptly, including intermediate sorted files consumed by later passes.
- [x] Successful completion leaves no initial or intermediate sorted files, while failure cleans all remaining temporary files and does not publish partial output.
- [x] The original input remains untouched throughout every merge pass.
- [x] Final output contains exactly the original Record multiset and satisfies the composite ordering across all intermediate sorted-file boundaries.
- [x] Tests use a very small MaxFilesPerMerge to force multiple merge passes with small inputs and do not require hundreds of physical test files.
- [x] Tests cover uneven final groups, equal keys in different sorted files, duplicate complete Records, Unicode text, and final Records with normalized LF output.
- [x] Multi-pass merging works independently of the parallel RecordBatch pipeline and remains correct with one sorting worker.
