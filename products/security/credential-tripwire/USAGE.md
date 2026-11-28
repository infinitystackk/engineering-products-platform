# Usage

`python3 src/credential_tripwire.py PATH [--json]` scans a local directory. Exit 1 means likely matches were found, 0 means a complete scan found none, and 2 means the scan was incomplete or input invalid. Output always redacts values. JSON mode is intended for CI parsing.
