# Security

- The tool performs no network access and requires no secrets.
- It reads one user-selected regular file and limits input size and row count.
- It refuses symbolic-link input and output files.
- It never executes content from the CSV.
- Output omits issue titles and bodies to reduce accidental disclosure.
- Existing output files are not overwritten.
- Review and protect report files according to the sensitivity of the source export.

The package generator runs this repository-controlled template with a fixed test command, a short timeout, a temporary home directory, and an allowlisted environment. This local demo does not provide an OS-level sandbox; it does not execute customer-supplied source code.
