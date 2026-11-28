# Security

The probe has bounded retries/timeouts and never logs response bodies or query strings. It accepts arbitrary hostnames, so restrict its use to authorized targets and account for SSRF risks if wrapping it in a service. No server component is included.
