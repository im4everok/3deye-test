DearApplicant,
Thank youforapplyingfortheSeniorDeveloperpositionat3dEYE.
Aspartof ourselectionprocess,wekindlyask youtocomplete a testassignment. This assignment is
designed to assess your approach to memory management,
multithreading/concurrency,andperformanceoptimization.Thereisnosinglecorrect solution, but
we are particularly interested in howyoutackle the problem.
Once completed,please submityoursolutionas aGitHubrepositorylink to hr@3deye.me.
Please write clean, structured, testable, and easy-to-read code. We value simplicity,
correctness, maintainability, and sound engineering decisions over unnecessary complexity or
premature optimization.
We’d like to see:
• clean, maintainable code
• clear structure and architecture
• logical separation of responsibilities
• testable design and code that can be easily verified
• practical technical decisions
• code that is easy to read, extend, and reason about
• thoughtful handling of edge cases
Advanced or unusual approaches — such as memory-mapped files, custom sorting strategies,
SIMD, or other low-level optimizations — are welcome only as a bonus. They do not
compensate for poor fundamentals.
If the solution is not clean, correct, testable, and maintainable, advanced techniques will not be
considered an advantage. Complexity without solid engineering quality is a negative signal, not
a strength.
The use of AI tools is allowed and welcome. However, the final result is fully the candidate’s
responsibility. If we see typical AI-generated issues,such as incorrect edge case handling,
overengineered abstractions, inconsistent style, dead or irrelevant code, hallucinated APIs,
shallow tests, or code the candidate clearly did not review critically — this will reduce the
evaluation score. There is no single "correct" structure for this assignment, but our preferred
approach is vertical feature-based organization (vertical slice architecture).
AI can help with implementation, but it cannot replace engineering judgment. Using AI is fine.
Submitting unreviewed AI output is not.
TestAssignment
Yourtask istoprocess a largetextfile where eachline followsthe format:
<Number>. <String>
Example Input:
415.Apple
30432. Something something something
1. Apple
32. Cherry isthebest
2. Banana is yellow
Sorting Criteria:
1. First, sort by the string part (alphabetically).
2. Iftwolines have the same string,sortby thenumber(ascending).
Expected Output:
1. Apple
415.Apple
2. Banana is yellow
32. Cherry isthebest
30432. Something something something
Implementation Requirements
YoumustdeveloptwoC# programs:
1. Test File Generator
o Createsatextfileofthedescribedformat.
o Theremustbe somenumber oflines withthe same String part.
o Allowsspecifying the file size.
2. Sorter
o Sortsthe file accordingtothegivencriteria.
o Musthandle very large files(~100GB) efficiently.
Evaluation Criteria
Yoursolutionwill be assessed based on:
• Codequality and readability.
• Performance considerations. Benchmarking and performance testing will be
considered a bonus.
• Memorymanagement.
• Test coverage toensurereliability.
• Multithreading and concurrency.
Ifyouhaveanyquestions,feelfree toreachout. We look
forward to reviewing yoursolution!
Bestregards,
3dEYEHiring Team