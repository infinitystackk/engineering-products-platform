# Security

The scanner reads regular files locally, never follows symlinks, limits file size/count, and redacts matched values. It does not upload data. It is not a substitute for git history scanning, a provider's revocation workflow, or dedicated secret detection. Treat all findings as sensitive.
