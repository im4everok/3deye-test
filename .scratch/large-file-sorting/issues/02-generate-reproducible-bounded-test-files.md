# 02: Generate reproducible bounded test files

**What to build:** Add a Generator console application that streams a valid test file up to a caller-specified maximum byte count. Every generated file contains duplicate-text pairs with independently generated numbers, and a caller can reproduce a file from a supplied or reported seed.

**Blocked by:** 01: Sort small files through the Sorter CLI

**Status:** ready-for-agent

- [ ] The Generator is an independent .NET 10 console executable in the existing solution and uses the established public-console testing approach.
- [ ] It accepts required `--output` and `--size` options and optional `--seed`, validates arguments, writes diagnostics to standard error, and returns zero only after successful generation.
- [ ] Size is interpreted as a maximum integer byte count, including UTF-8 Record bytes and LF bytes; the completed file never exceeds it.
- [ ] Output is UTF-8 without a byte-order mark and uses the canonical form number, dot, one space, nonempty text, and LF for every Record.
- [ ] Records are generated in pairs with identical text and independently generated non-negative `long` numbers; different pairs draw from a bounded phrase pool based on a built-in word dictionary.
- [ ] A pair is written only when both complete Records fit in the remaining budget, so generation never emits a truncated Record, padding, or a final unpaired Record.
- [ ] A target too small for the initial valid pair fails clearly, returns a nonzero exit code, and leaves no published output.
- [ ] A supplied seed reproduces the same file under the same application and runtime behavior, while an omitted seed is chosen randomly and printed so the run can be reproduced.
- [ ] Generation uses a local seeded pseudo-random generator where reproducibility is required and does not depend on an external dictionary file or service.
- [ ] Output is written through buffered sequential streaming without accumulating all generated Records in memory.
- [ ] Existing output files are never overwritten, and argument or output failures do not destroy existing data.
- [ ] End-to-end tests verify Record syntax, duplicate-text pairs, independent numeric variation, exact size accounting including multibyte UTF-8 text, LF termination, and output size never exceeding the limit.
- [ ] Tests verify deterministic seeded output, reporting of an automatically selected seed, tiny-target behavior, invalid arguments, and overwrite protection.
- [ ] Generated output from a successful small run can be consumed successfully by the Sorter delivered in Ticket 01.
