# MLOps

Status: **Foundation in progress**. This is a real tenant-scoped model registry vertical slice, not a complete or production-ready ML platform.

## Implemented

- Tenant-admin protected API under `/api/mlops`.
- Immutable model versions scoped to a tenant and shared platform project.
- Model binaries are uploaded to the shared artifact registry; the model version records the artifact ID and SHA-256 digest.
- Framework, task, model format and reproducibility metadata validation. Credential-like metadata keys are rejected.
- Evaluation evidence records reference an immutable report artifact, dataset SHA-256 fingerprint, evaluator identity/version and finite numeric metrics.
- Promotion history records model versions promoted to project environments. Environment tier must match the requested stage.
- Staging promotion requires an evaluation evidence record. Production promotion is blocked until the shared approval workflow, OIDC deployment and model-serving integration are implemented.
- Audit events for model registration, evaluation evidence and promotion.
- Workspace UI supports model artifact upload, registration, evaluation report upload, evidence review and non-production promotion history.
- All model and report artifacts are tenant-scoped through the shared artifact API and integrity-checked on download.

## API

- `GET /api/mlops/models?projectId={guid}`
- `POST /api/mlops/models`
- `GET /api/mlops/models/{modelVersionId}`
- `GET /api/mlops/models/{modelVersionId}/evaluations`
- `POST /api/mlops/models/{modelVersionId}/evaluations`
- `GET /api/mlops/models/{modelVersionId}/promotions`
- `POST /api/mlops/models/{modelVersionId}/promotions`

Register a model only after uploading its binary to `POST /api/artifacts`. The immutable version stores the artifact ID and SHA-256. Evaluation reports are uploaded to the same artifact registry before the evaluation evidence is recorded.

## Explicit limits

- Evaluation metrics and report files are recorded as supplied evidence; the platform does not execute inference, recompute metrics or certify the report.
- No training jobs, experiment tracking, hyperparameter search, feature store, dataset versioning, data lineage or model explainability runtime yet.
- No model-serving runtime, Kubernetes deployment controller, canary/blue-green rollout, rollback automation or production promotion yet.
- No drift/bias monitoring, online feature monitoring, inference telemetry, model cards or automated governance policy engine yet.
- No cloud training adapters or provider-native managed ML services are enabled.
- No MLOps-specific GitHub Actions/Azure DevOps release templates or OIDC federation workflow is enabled yet.

The registry is useful now for artifact integrity, version inventory, reproducibility metadata, evaluation evidence and controlled non-production promotion history. It must not be described as training or deploying models.
