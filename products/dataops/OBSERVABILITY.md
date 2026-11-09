# DataOps observability

The isolated DataOps worker exposes a Prometheus scrape endpoint on its internal service port 9090. The endpoint emits bounded-cardinality metrics only; tenant IDs, project IDs, dataset names, row values and credentials are never labels.

Metrics include:
- Pipeline run totals by terminal status.
- Connector retries.
- Rows read and committed.
- Active worker runs.
- Queue depth and oldest queued run age.

The Compose stack provisions Prometheus at http://127.0.0.1:9090 and Grafana at http://127.0.0.1:3002. Grafana loads the DataOps dashboard and Prometheus datasource automatically. Set GRAFANA_ADMIN_PASSWORD in the local environment before exposing Grafana beyond localhost.

Prometheus alert rules cover worker unavailability, queue backlog, queue age and repeated run failures. Alertmanager routing/notification delivery is not configured by this local stack; connect the organization's approved notification receiver before relying on these alerts operationally.

Worker counters are process-local and reset on worker restart. Run history and quality results remain durable in PostgreSQL and are the system of record.
