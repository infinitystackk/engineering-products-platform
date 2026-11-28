# Troubleshooting

- `URL must be absolute HTTP(S)`: include `http://` or `https://` and a host.
- `network error`: confirm DNS, listener, firewall and TLS trust from the same environment.
- HTTP 4xx/5xx responses are unhealthy; use a dedicated readiness endpoint with an appropriate status code.
- The product does not support authentication; do not place credentials in the URL.
