# 01: Sort small files through the Sorter CLI

**What to build:** Establish the .NET solution and deliver a Sorter console application that correctly sorts an input fitting in one bounded RecordBatch. A user can provide an input and a new output path, receive correctly ordered Records with their original content preserved, and get clear failures for invalid input or unsafe output requests.

**Blocked by:** None (can start immediately)

**Status:** resolved

- [x] The solution targets .NET 10 and contains the Sorter executable and an xUnit test project with no unnecessary architectural projects or dependencies.
- [x] The Sorter accepts required `--input` and `--output` options, validates them, writes diagnostics to standard error, and returns zero only after a successful sort.
- [x] The assignment example produces the required ordering through the public console interface, including both `415.Apple` and `1. Apple` delimiter forms.
- [x] Records are compared by complete string part using `StringComparer.Ordinal`, then by ascending non-negative `long` when string parts are identical.
- [x] In-memory sorting uses one bounded RecordBatch populated through sequential input reading rather than an all-lines convenience API.
- [x] The parser splits at the first dot, accepts zero or one delimiter space, rejects additional immediate delimiter padding, preserves all remaining text without trimming, and allows later dots in the text.
- [x] Blank lines, missing delimiters, empty text, signed or non-decimal numbers, numeric overflow, and invalid UTF-8 are rejected with a nonzero exit code, one-based line number where applicable, and a concise reason.
- [x] Valid UTF-8 with an optional initial byte-order mark is accepted, and output is UTF-8 without a byte-order mark.
- [x] Every written Record preserves its original content excluding its input line ending; output uses LF and terminates every Record, including an originally unterminated final Record.
- [x] Empty input produces an empty output, and single-Record input produces that Record without canonicalizing its delimiter.
- [x] Records whose complete keys are equal are not required to retain their original relative order.
- [x] Existing output files and input/output path collisions are rejected without modifying either file.
- [x] Malformed input and other failures preserve the original input and do not publish a partial output file.
- [x] Console-level tests verify both adjacent output ordering and exact preservation of the input Record multiset, including duplicates.
- [x] Focused parser and comparer tests cover case-sensitive ordinal behavior, Unicode, internal and trailing whitespace, zero, `long.MaxValue`, and malformed Record variations without testing private implementation details.
- [x] Tests use isolated temporary storage and do not depend on machine culture, execution order, or processor count.
