# 05: Bound merge fan-in and reclaim Sorted Runs

**What to build:** Allow users to bound the number of Sorted Runs merged at once. When more runs exist, the Sorter creates larger intermediate runs through additional merge passes, deletes exhausted inputs, and still produces exactly one correct final output without exhausting handles or merge buffers.

**Blocked by:** 03: Sort multiple Chunks with external Sorted Runs

**Status:** ready-for-agent

- [ ] The Sorter accepts and validates optional `--merge-fan-in`, defaults it to 128, and rejects values that cannot perform a merge.
- [ ] No merge pass opens more than the configured number of input runs, and each open run has a bounded reader and buffer.
- [ ] Merge buffer memory is included in resource validation and configuration so a large fan-in cannot silently bypass the memory budget.
- [ ] When the number of runs exceeds the fan-in, groups are merged into larger intermediate Sorted Runs until one final pass can publish the sorted output.
- [ ] Intermediate runs use the same binary representation, original Record preservation, and composite comparer as initial runs.
- [ ] Each exhausted input run is closed and deleted promptly, including intermediate runs consumed by later passes.
- [ ] Successful completion leaves no initial or intermediate runs, while failure cleans all remaining temporary files and does not publish partial output.
- [ ] The original input remains untouched throughout every merge pass.
- [ ] Final output contains exactly the original Record multiset and satisfies the composite ordering across all intermediate-run boundaries.
- [ ] Tests use a very small fan-in to force multiple merge levels with small inputs and do not require hundreds of physical test runs.
- [ ] Tests cover uneven final groups, equal keys in different runs, duplicate complete Records, Unicode text, and final Records with normalized LF output.
- [ ] Multi-pass merging works independently of the parallel Chunk pipeline and remains correct with one sorting worker.
