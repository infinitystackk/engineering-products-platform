# Environment Contract Auditor

Offline validator for environment configuration keys against a committed contract. It detects missing/unexpected/duplicate/empty/placeholder entries and prints key names only—never configuration values. It does not evaluate shell syntax, expand variables, or validate whether credentials are authentic.

## Install and run

Python 3.9+, standard library only:

```sh
python3 src/env_contract_auditor.py .env required-keys.txt
python3 -m unittest discover -s tests -v
```

Use a sanitized fixture or protected local file. Do not commit real `.env` values. Exit codes: 0 contract satisfied, 1 mismatch, 2 malformed or inaccessible input.

## Rationale and limits

The Twelve-Factor App recommends separating deploy-specific config from code: https://12factor.net/config

This checker only validates presence and obvious placeholders. It cannot establish safe storage, validity, least privilege, rotation or secret secrecy. Use a secret manager and never include live credentials in test reports.
