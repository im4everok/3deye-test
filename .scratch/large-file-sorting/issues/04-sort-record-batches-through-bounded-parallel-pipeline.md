# 04: Sort RecordBatches through a bounded parallel pipeline

**What to build:** Let the Sorter sort independent RecordBatches concurrently while one sequential reader supplies them through a bounded channel. Users can select the worker count without causing unbounded queued work or multiplying memory usage beyond the configured approximate RecordBatch-data budget.

**Blocked by:** 03: Sort multiple RecordBatches with external SortedFiles

**Status:** resolved

- [x] The Sorter accepts and validates optional `--workers`, defaulting to the smaller of the logical processor count and four.
- [x] One sequential input reader supplies RecordBatches through a bounded channel, and a full channel applies backpressure instead of allowing unlimited reads.
- [x] A bounded set of workers sorts RecordBatches and writes independent SortedFiles; no workers write concurrently to the same sorted file or to final output.
- [x] The approximate memory budget covers the RecordBatch being read, queued RecordBatches, and actively sorted RecordBatches together rather than being applied independently per worker.
- [x] Individual RecordBatch allowances and channel capacity are derived from the total budget and worker configuration, including conservative object and collection overhead.
- [x] A worker count of one preserves correct sequential behavior and exercises the same external-sort correctness path.
- [x] Multiple workers preserve all parsing, ordering, Record-content, and Record-multiset guarantees across RecordBatch and sorted file boundaries.
- [x] Worker, channel, read, write, and parse failures propagate to the command, cancel remaining work safely, return a nonzero exit code, and preserve the original input.
- [x] Failure and completion paths finish or dispose workers and channel resources without deadlocks, abandoned tasks, published partial output, or orphaned temporary sorted files.
- [x] The final merger remains sequential and bounded; parallel RecordBatch sorting does not alter merge semantics.
- [x] Tests force multiple RecordBatches with small budgets and compare required ordering and exact Record multisets using one and multiple workers.
- [x] Tests exercise duplicate keys across concurrently produced sorted files and verify that results do not depend on worker scheduling or processor count.
- [x] Concurrency tests are repeatable and use behavioral assertions rather than timing assumptions or implementation-specific mocks.
