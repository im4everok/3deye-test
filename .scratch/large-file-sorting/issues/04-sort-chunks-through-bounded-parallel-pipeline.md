# 04: Sort Chunks through a bounded parallel pipeline

**What to build:** Let the Sorter sort independent Chunks concurrently while one sequential reader supplies them through a bounded channel. Users can select the worker count without causing unbounded queued work or multiplying memory usage beyond the configured approximate Chunk-data budget.

**Blocked by:** 03: Sort multiple Chunks with external Sorted Runs

**Status:** ready-for-agent

- [ ] The Sorter accepts and validates optional `--workers`, defaulting to the smaller of the logical processor count and four.
- [ ] One sequential input reader supplies Chunks through a bounded channel, and a full channel applies backpressure instead of allowing unlimited reads.
- [ ] A bounded set of workers sorts Chunks and writes independent Sorted Runs; no workers write concurrently to the same run or to final output.
- [ ] The approximate memory budget covers the Chunk being read, queued Chunks, and actively sorted Chunks together rather than being applied independently per worker.
- [ ] Individual Chunk allowances and channel capacity are derived from the total budget and worker configuration, including conservative object and collection overhead.
- [ ] A worker count of one preserves correct sequential behavior and exercises the same external-sort correctness path.
- [ ] Multiple workers preserve all parsing, ordering, Record-content, and Record-multiset guarantees across Chunk and run boundaries.
- [ ] Worker, channel, read, write, and parse failures propagate to the command, cancel remaining work safely, return a nonzero exit code, and preserve the original input.
- [ ] Failure and completion paths finish or dispose workers and channel resources without deadlocks, abandoned tasks, published partial output, or orphaned temporary runs.
- [ ] The final merger remains sequential and bounded; parallel Chunk sorting does not alter merge semantics.
- [ ] Tests force multiple Chunks with small budgets and compare required ordering and exact Record multisets using one and multiple workers.
- [ ] Tests exercise duplicate keys across concurrently produced runs and verify that results do not depend on worker scheduling or processor count.
- [ ] Concurrency tests are repeatable and use behavioral assertions rather than timing assumptions or implementation-specific mocks.
