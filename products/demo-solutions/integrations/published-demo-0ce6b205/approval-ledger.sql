BEGIN;
CREATE SCHEMA release_gate;
REVOKE ALL ON SCHEMA release_gate FROM PUBLIC;
CREATE TABLE release_gate.approval_consumption (
    namespace text NOT NULL,
    ticket text NOT NULL,
    digest text NOT NULL,
    consumed_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (namespace, ticket)
);
REVOKE ALL ON TABLE release_gate.approval_consumption FROM PUBLIC;
COMMIT;
