# Troubleshooting

- `scan root must be a real directory`: pass an existing directory, not a symlink.
- `scan exceeded the 20000-file limit`: narrow the directory or exclude generated content before scanning.
- Permission errors on individual files are skipped; ensure the intended source tree is readable.
- A finding is a heuristic. Confirm safely and rotate any credential that may have been exposed.
