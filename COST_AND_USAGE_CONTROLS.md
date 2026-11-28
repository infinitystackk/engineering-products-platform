# Cost and Usage Controls

The current research adapter is unauthenticated public GitHub search with a maximum of 20 issues per call, a 12-second HTTP timeout and an API rate limit of five workflow requests per client IP per ten minutes. Local validation, scoring, tests and packaging do not call a paid provider; execution records use zero model tokens and zero estimated AI cost. The package test subprocess has a 30-second timeout.

No model-provider budget, durable scheduler, job retry queue, CPU/memory quota, process sandbox, global concurrency control, or per-tenant spend alert exists. The `PRODUCT_FACTORY_SCHEDULED_RESEARCH` environment flag is a display/configuration value only; it does not schedule work.

