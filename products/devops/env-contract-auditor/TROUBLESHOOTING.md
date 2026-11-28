# Troubleshooting

- A value is never shown; inspect the protected local file yourself.
- `line ... is not KEY=value syntax`: remove unsupported shell syntax and use one assignment per line.
- `required-key file ... invalid key`: use a valid variable identifier.
- If `.env` includes optional keys, add them to the contract so they are not reported as unexpected.
