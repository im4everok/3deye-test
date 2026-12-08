# 02: Generate reproducible bounded test files

**What to build:** Add a Generator console application that streams a valid test file up to a caller-specified maximum byte count. Every generated file contains duplicate-text pairs with independently generated numbers, and a caller can reproduce a file from a supplied or reported seed.

**Blocked by:** 01: Sort small files through the Sorter CLI

**Status:** resolved

- [x] The Generator is an independent .NET 10 console executable in the existing solution and uses the established public-console testing approach.
- [x] It accepts required `--output` and `--size` options and optional `--seed`, validates arguments, writes diagnostics to standard error, and returns zero only after successful generation.
- [x] Size is interpreted as a maximum integer byte count, including UTF-8 Record bytes and LF bytes; the completed file never exceeds it.
- [x] Output is UTF-8 without a byte-order mark and uses the canonical form number, dot, one space, nonempty text, and LF for every Record.
- [x] Records are generated in pairs with identical text and independently generated non-negative `long` numbers; different pairs draw from a bounded phrase pool based on a built-in word dictionary.
- [x] A pair is written only when both complete Records fit in the remaining budget, so generation never writes a truncated Record, padding, or a final unpaired Record.
- [x] A target too small for the initial valid pair fails clearly, returns a nonzero exit code, and leaves no published output.
- [x] A supplied seed reproduces the same file under the same application and runtime behavior, while an omitted seed is chosen randomly and printed so the run can be reproduced.
- [x] Generation uses a local seeded pseudo-random generator where reproducibility is required and does not depend on an external dictionary file or service.
- [x] Output is written through buffered sequential streaming without accumulating all generated Records in memory.
- [x] Existing output files are never overwritten, and argument or output failures do not destroy existing data.
- [x] End-to-end tests verify Record syntax, duplicate-text pairs, independent numeric variation, exact size accounting including multibyte UTF-8 text, LF termination, and output size never exceeding the limit.
- [x] Tests verify deterministic seeded output, reporting of an automatically selected seed, tiny-target behavior, invalid arguments, and overwrite protection.
- [x] Generated output from a successful small run can be consumed successfully by the Sorter delivered in Ticket 01.
