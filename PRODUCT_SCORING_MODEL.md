# Product Scoring Model

Each factor is supplied by a signed-in operator on a 1–5 scale, with a required 10–500 character rationale. The score is rounded from `sum(weight × rating / 5)` to an integer out of 100.

| Factor | Weight |
|---|---:|
| Problem frequency | 20% |
| Affected users | 15% |
| Severity and impact | 15% |
| Gap in existing solutions | 15% |
| Automation potential | 10% |
| Technical feasibility | 10% |
| Reusability | 10% |
| Maintenance cost | 5% |

The API validates completeness and persists the factors, score, and a human-reviewed provenance note. It does not independently verify rationales or generate market/revenue forecasts. The dashboard makes no AI scoring claim.

