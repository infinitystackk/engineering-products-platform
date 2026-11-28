# Research Source Catalog

## Configured source

| Source | Access | Data collected | Limits |
|---|---|---|---|
| GitHub Issues Search API | Public unauthenticated REST search | Issue URL, title, bounded body excerpt, repository and creation date | Up to 20 results per request; API request is bounded by a 12-second timeout and response-size limit; subject to public API availability and rate limits |

The adapter uses an explicit GitHub host and validates returned issue/repository URLs. It does not scrape pages, fetch private content, run issue text, or use search result totals as demand estimates. Public results may be incomplete, duplicated or noisy.

Reddit, Stack Overflow, GitHub Discussions, CNCF, cloud vendor documentation, incident reports and commercial product research are not integrated. Research source text must be treated as untrusted evidence.

