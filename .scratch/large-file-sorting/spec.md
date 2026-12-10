# Large File Generator and External Sorter

Status: ready-for-agent

## Problem Statement

The applicant needs to submit a clean, testable C# solution for generating and sorting text files containing records in the assignment's number-and-string format. The sorter must handle files around 100 GB without loading the complete input into memory, must order records by string and then by ascending number for equal strings, and must use concurrency without unbounded resource consumption. The solution must demonstrate sound engineering fundamentals rather than relying on APIs, memory mapping, or other unnecessary complexity.

## Solution

Deliver one .NET solution containing two independently executable console applications: a Generator and a Sorter. The Generator streams reproducible pseudo-random records to disk, deliberately produces duplicate string keys, and treats its size argument as a maximum byte count. The Sorter uses external merge sort: it reads bounded RecordBatches, sorts them, writes binary SortedFiles, and merges those sorted files through a bounded priority queue. RecordBatch sorting uses a bounded worker pipeline, while input reading and final output remain sequential. Both programs validate their arguments, preserve user data, report failures clearly, and clean up incomplete work.

The public console interfaces are the primary verification seam. A caller can generate a file, sort it, and verify the resulting records without depending on implementation-specific interfaces.

## User Stories

1. As an evaluator, I want two independently runnable C# console programs, so that I can exercise generation and sorting without hosting additional services.
2. As an evaluator, I want a single solution with a clear feature-based structure, so that I can navigate and review the implementation easily.
3. As an operator, I want to specify the Generator's output path and maximum size, so that I can create input files appropriate for my available storage.
4. As an operator, I want the generated file never to exceed the requested byte count, so that generation respects my disk-space limit.
5. As an operator, I want every generated Record to be complete and newline-terminated, so that the Sorter never receives a truncated generated line.
6. As an evaluator, I want generated records to contain repeated string parts, so that the numeric tie-breaker is exercised by realistic input.
7. As an evaluator, I want generated numbers to vary independently within duplicate-text pairs, so that equal strings can be verified in ascending numeric order.
8. As an operator, I want to supply a random seed, so that I can reproduce a particular generated file.
9. As an operator, I want an omitted seed to be chosen automatically and printed, so that I can have varied generation without losing reproducibility.
10. As an operator, I want generation rejected when the requested size cannot contain the required duplicate-text pair, so that the tool does not silently violate its output guarantee.
11. As an operator, I want existing output files to be protected from overwriting, so that running either program cannot accidentally destroy previous work.
12. As an operator, I want clear command-line errors and nonzero failure exit codes, so that I can diagnose failures and automate the programs safely.
13. As an evaluator, I want the Sorter to reproduce the assignment's example ordering, so that I can verify its primary behavior directly.
14. As an evaluator, I want records ordered by their complete string parts and then by ascending number when those strings are identical, so that duplicate keys are handled correctly.
15. As an evaluator, I want deterministic ordinal case-sensitive string comparison, so that results do not vary with the machine's current culture.
16. As an operator, I want the Sorter to preserve each original Record's content apart from normalizing output line endings, so that sorting does not rewrite numbers, delimiters, whitespace within text, or other record data.
17. As an operator, I want empty input to produce an empty output and single-record input to produce that record, so that small files behave naturally.
18. As an operator, I want a final input line without a newline to be accepted, so that a common text-file variation does not cause data loss.
19. As an operator, I want malformed input to stop the sort with a line number and reason, so that invalid data is not silently skipped or mis-sorted.
20. As an operator, I want the original input preserved after success or failure, so that sorting never destroys my source data.
21. As an operator, I want incomplete output and temporary sorted files removed after failure, so that I cannot mistake partial results for a successful sort.
22. As an operator, I want to configure the approximate memory budget, so that I can execute the Sorter within my machine's constraints.
23. As an operator, I want queued and actively sorted RecordBatches to share that budget, so that concurrency cannot multiply memory consumption without limit.
24. As an evaluator, I want bounded parallel RecordBatch sorting, so that the solution demonstrates useful concurrency without unbounded thread or queue growth.
25. As an operator, I want to configure the worker count, so that I can compare sequential and parallel behavior and tune execution.
26. As an operator, I want a configurable temporary directory, so that I can place temporary sorted files on a drive with sufficient capacity.
27. As an operator, I want a bounded MaxFilesPerMerge with intermediate merge passes when necessary, so that the Sorter does not exhaust file handles or merge buffers.
28. As an operator, I want exhausted SortedFiles deleted during merging and all remaining sorted files cleaned up afterward, so that temporary storage is reclaimed promptly.
29. As an operator, I want documented disk requirements and clear disk-full failures, so that insufficient storage is reported rather than causing unexplained corruption.
30. As an evaluator, I want the same input to sort correctly with different worker counts and forced small resource limits, so that concurrency and multi-pass merging are verifiable on small test data.
31. As an evaluator, I want tests to verify both ordering and preservation of the complete input Record multiset, so that a test cannot pass after records are duplicated or lost.
32. As an applicant, I want command examples and resource trade-offs documented, so that an evaluator can execute and assess the solution without guessing its assumptions.
33. As an evaluator, I want optional performance measurements separated from correctness tests, so that benchmarking does not make the normal test suite slow or unreliable.

## Implementation Decisions

### Solution and module structure

- Build one .NET 10 solution with two thin console executables named Generator and Sorter, one `LargeFileSorting` class library, unit and integration test projects, and an optional benchmark project.
- Organize the library as vertical slices: Records, Generation, and Sorting each own their logic and file I/O. Small shared folders hold `StagedOutputFile` and `CommandLineOptions`.
- Each executable's `Program.cs` is its composition root: it parses options, constructs feature objects explicitly, and maps failures to diagnostics and exit codes.
- Use concrete instance classes with constructor parameters. Do not introduce interfaces without a second implementation, dependency-injection containers, service locators, or a general-purpose file-system abstraction. Do not use async where all work is CPU-bound or uses synchronous file I/O.
- Installing and verifying the .NET 10 SDK is a prerequisite because the current environment does not expose a `dotnet` command on its PATH.

### Command-line contracts

- Generator accepts required `--output` and `--size` options and an optional `--seed` option. Size is an integer byte count.
- Sorter accepts required `--input` and `--output` options and optional `--memory`, `--workers`, `--temp-directory`, and `--max-files-per-merge` options. Memory is an integer byte count.
- The default approximate RecordBatch-data memory budget is 256 MB.
- The default sorting worker count is the smaller of the logical processor count and four. A worker count of one must exercise the same correctness path without requiring parallel execution.
- The default MaxFilesPerMerge is 128. Lower values are supported to exercise intermediate merges with small tests.
- Use a unique temporary working directory beneath the configured temporary parent. The system temporary location is the default parent.
- Print normal operational information to standard output and diagnostics to standard error. Return zero on success and a nonzero code for invalid arguments, malformed input, I/O failure, or internal failure.
- Reject missing files, invalid numeric options, inaccessible directories, existing output paths, and input/output path collisions before processing whenever possible.

### Record model and parsing

- A Record is one input line containing a non-negative decimal `long`, a dot delimiter, an optional single ASCII space, and a nonempty string part.
- The Generator's canonical representation is UTF-8 without a byte-order mark, containing number, dot, one space, text, and LF.
- The Sorter accepts valid UTF-8 input with an optional initial byte-order mark and rejects invalid byte sequences. Output is UTF-8 without a byte-order mark.
- The Sorter accepts either no space or one space after the first dot, matching both forms shown in the assignment.
- Split at the first dot only. Later dots belong to the string part.
- After consuming the optional delimiter space, reject another immediately following space rather than treating arbitrarily padded delimiters as valid.
- Do not trim the remaining string part. Internal and trailing whitespace is data and participates in ordering.
- Reject blank lines, missing delimiters, empty text, signs, non-decimal number parts, and numbers greater than `long.MaxValue`.
- Accept the last input record without a line ending. Generated and sorted output always uses LF and ends every written Record with LF.
- Preserve original Record content excluding its input line ending. Sorting must not canonicalize `415.Apple` into `415. Apple` or otherwise rewrite the record.
- A single malformed Record aborts the entire sort. Report its one-based line number and a concise reason. Do not provide a skip-invalid mode.

### Ordering semantics

- Compare string parts using `StringComparer.Ordinal`, which is case-sensitive and culture-independent.
- If string parts are identical, compare numeric parts in ascending order.
- Records for which both keys are equal may appear in either relative order; stable sorting is not required.
- Use the same comparer for in-memory RecordBatch sorting and every merge pass.
- Tests must compare parsed keys and preserve original record content rather than assuming .NET sorting APIs are stable.

### Generation

- Generate a small bounded phrase pool from a built-in word dictionary. Do not require an external dictionary service or file.
- Use a local pseudo-random generator initialized from the supplied seed. Do not use `Random.Shared` when reproducibility is required.
- Generate Records in pairs: both members of a pair have identical text and independently generated non-negative numbers. Different pairs draw from the phrase pool.
- Write a pair only when both complete UTF-8 records, including LF bytes, fit within the remaining size budget. This guarantees duplicates and avoids a final unpaired Record.
- Stop before exceeding the requested size. The result may be smaller by less than one pair and must never contain padding or truncated text.
- Reject a target that cannot contain the initial valid pair; remove any incomplete output before returning failure.
- If the seed is omitted, choose one randomly and print it before or during successful completion so the file can be reproduced.
- Use buffered sequential output. Generation is deliberately single-threaded because it is not the computational bottleneck.

### External sorting

- Read the input sequentially with buffered I/O. Never create an all-lines collection or load the whole file into one string or byte array.
- Fill a RecordBatch with complete Records until its conservatively estimated managed-memory cost reaches its derived allowance.
- The memory option is an approximate total budget for Record data. Each worker owns at most one RecordBatch, so each RecordBatch's capacity is `memory / workers`. It is not an exact process-wide RSS guarantee; fixed 64 KiB I/O buffers are documented separately.
- Estimate each Record's object, string, and list-slot overhead in addition to its UTF-16 characters, rather than counting only input bytes.
- Use one sequential reader exposed as a lazy sequence of RecordBatches, consumed by `Parallel.ForEach` with a non-buffering partitioner so each worker takes exactly one RecordBatch at a time.
- Workers sort RecordBatches and write independent binary SortedFiles. Workers must not write concurrently to the same sorted file or final output.
- A SortedFile stores length-delimited binary data rather than delimiter-based temporary text. Its representation must retain the parsed keys and original Record content needed for merging and output.
- After all initial sorted files are available, merge them by holding at most one current Record per open sorted file in a priority queue.
- On each merge iteration, dequeue the smallest current Record, write it, advance only its source sorted file, and enqueue that sorted file's next Record if one exists.
- Open no more than the configured maximum files per merge at once. If more sorted files exist, merge groups into larger intermediate sorted files until a final pass can produce the output.
- Each open sorted file uses one fixed 64 KiB buffer; document the merge's buffer cost for the configured MaxFilesPerMerge.
- Open sorted files with delete-on-close so that each is deleted as soon as it is exhausted. Clean up all remaining temporary sorted files in failure and success paths.
- Write final output through a staging file in the destination location and publish it only after a completely successful merge. The original input remains untouched.
- Do not run a free-space preflight; any static estimate is either too loose to help or too conservative for 100 GB inputs. Document the disk requirement and report disk-full I/O failures through the normal cleanup path.

### Documentation and operational behavior

- Document exact generation and sorting commands, the maximum-size guarantee, ordinal comparison, strict malformed-input handling, non-stable ties, and the non-negative `long` range.
- Document that external sorting trades disk for bounded memory. With untouched input and separate output, the conservative additional-space budget is actual temporary sorted-file size plus final output size.
- State that deleting exhausted sorted files reduces usage over time but does not prove a smaller worst-case peak.
- Include guidance for selecting temporary storage and memory/worker settings. Do not claim that increasing parallelism always improves throughput.

## Testing Decisions

- Use the two public console interfaces as the primary end-to-end test seam. Tests should invoke generation and sorting as a user would, then inspect files, exit codes, and diagnostics.
- Use focused unit tests only for behavior that is cumbersome to isolate through the console interface, principally Record parsing and composite comparison. Do not test private helper calls, queue operations, serialization details, or mock internal interactions.
- Every sorting correctness test must verify both that adjacent output Records satisfy the composite comparer and that the output contains exactly the input Record multiset.
- Use unique temporary directories per test and remove them after each test. Do not depend on machine culture, test execution order, shared files, or a particular number of processors.
- Use xUnit with its built-in assertions; there is no existing test suite or prior art in this greenfield repository.
- Cover the assignment example exactly, including both accepted delimiter forms and preservation of their original content.
- Cover ordinal case behavior, Unicode text, internal and trailing whitespace, later dots in text, equal strings with ascending numbers, and completely equal keys without assuming stable order.
- Cover zero, `long.MaxValue`, overflow, signed numbers, blank lines, missing delimiters, empty text, excessive delimiter whitespace, optional UTF-8 byte-order marks, and malformed UTF-8 byte sequences.
- Cover empty input, one Record, an unterminated final Record, already sorted input, reverse-sorted input, and duplicate complete Records.
- Cover Generator duplicate guarantees, pair-level size accounting, UTF-8 byte counts, LF termination, seed reproducibility, printed automatically selected seeds, tiny targets, and refusal to overwrite.
- Force multiple RecordBatches and multiple merge passes with small memory and maximum files per merge settings. Execute equivalent inputs with one and multiple workers and verify identical required ordering and Record preservation.
- Verify that malformed input, including a late malformed Record processed with several workers, preserves the input, leave no published output, return nonzero exit codes, and clean temporary sorted files where the test environment can observe them reliably.
- Keep performance tests optional and separate. A small benchmark may compare worker counts and report elapsed time, memory estimates, and temporary bytes, but no normal test should require a real 100 GB file.

## Out of Scope

- Web APIs, HTTP endpoints, uploads, downloads, hosted background jobs, and distributed sorting.
- Exact byte-for-byte target-size generation, artificial padding, or truncating a final Record to meet an exact size.
- In-place modification of the input, overwrite-by-default behavior, or crash-unsafe output replacement.
- Memory-mapped sorting, SIMD, unsafe code, range/distribution partitioning, database-backed sorting, and custom low-level allocators.
- Temporary SortedFile compression in the initial implementation. It may be considered later only with representative benchmarks.
- A lenient mode that skips malformed Records or accumulates an unbounded error list.
- Culture-specific or case-insensitive alphabetical ordering.
- Stable ordering of Records whose string and numeric keys are both equal.
- Guaranteed support for a single pathological Record larger than the available memory budget; such input must fail clearly rather than causing uncontrolled allocation.
- Mandatory 100 GB integration tests or benchmark gates in the normal test suite.

## Further Notes

- Canonical domain terms are Record, RecordBatch, and SortedFile. A RecordBatch is a bounded group of Records in memory; a SortedFile is its sorted disk representation. Intermediate merge outputs are also SortedFiles.
- External merge sort is not the only external sorting algorithm, but it is the preferred general solution here because it handles arbitrary key distributions without splitter selection and primarily uses sequential I/O.
- Memory mapping does not eliminate the need for an external permutation algorithm or temporary storage.
- Optional future compression can reduce temporary storage at a CPU cost, but its ratio cannot be guaranteed for arbitrary input.
- Implementation should proceed test-first from the sequential external-sort baseline, then add bounded parallel RecordBatch sorting while retaining the same externally verified behavior.
