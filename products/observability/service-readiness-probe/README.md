# Service Readiness Probe

A small, bounded HTTP(S) readiness check for local services and CI smoke steps. It supports explicit timeout/retry limits, reports status and elapsed time, never stores the response body, and omits URL query strings from output to avoid leaking query tokens.

## Install and run

Python 3.9+, standard library only:

```sh
python3 src/service_readiness_probe.py http://127.0.0.1:8080/health/ready
python3 src/service_readiness_probe.py https://service.example/ready --timeout 2 --attempts 3
python3 -m unittest discover -s tests -v
```

Exit codes: 0 healthy (HTTP 2xx/3xx), 1 unhealthy, 2 invalid URL/options. Keep the timeout at or below 30 seconds and retries at or below five.

## Rationale and limits

Monitoring is a primary way service owners track health and availability (Google SRE): https://sre.google/sre-book/introduction/

This is a single endpoint probe, not a monitoring system or SLO evaluator. It does not prove dependency health, authenticate, follow redirects beyond urllib defaults, or capture response bodies. Only probe systems you are authorized to access.
