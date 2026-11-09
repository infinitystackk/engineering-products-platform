"use client";

import { useCallback, useEffect, useMemo, useState } from "react";

type Project = { id: string; name: string; slug: string };
type Pipeline = { id: string; projectId: string; slug: string; name: string; version: number; provider: string; pipelineType: string; definitionSha256: string; validationStatus: string; createdAtUtc: string };
type ApiError = { title?: string; errors?: Record<string, string[]>; error?: string };

const sampleDefinition = (provider: string, sourceSecret: string, targetSecret: string) => JSON.stringify({
  schemaVersion: "1.0", provider, pipelineType: "batch",
  source: { connector: "postgres", dataset: "sales.orders", secretRef: sourceSecret },
  transformations: [{ id: "normalize-orders", type: "sql", query: "select * from source" }],
  destination: { connector: provider === "azure" ? "azure-sql" : provider === "aws" ? "redshift" : "bigquery", dataset: "analytics.orders", secretRef: targetSecret },
  qualityRules: [{ id: "order-id-required", type: "not-null", column: "order_id" }, { id: "order-id-unique", type: "unique", column: "order_id" }]
}, null, 2);

async function readError(response: Response) {
  try {
    const body = await response.json() as ApiError;
    return Object.values(body.errors ?? {}).flat().join(" ") || body.error || body.title || `Request failed (${response.status}).`;
  } catch { return `Request failed (${response.status}).`; }
}

export default function DataOpsWorkspace() {
  const [projects, setProjects] = useState<Project[]>([]);
  const [projectId, setProjectId] = useState("");
  const [pipelines, setPipelines] = useState<Pipeline[]>([]);
  const [slug, setSlug] = useState("daily-orders");
  const [name, setName] = useState("Daily orders");
  const [version, setVersion] = useState("1");
  const [provider, setProvider] = useState("azure");
  const [sourceSecret, setSourceSecret] = useState("sales-source");
  const [targetSecret, setTargetSecret] = useState("analytics-target");
  const [definition, setDefinition] = useState(sampleDefinition("azure", "sales-source", "analytics-target"));
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);

  const loadProjects = useCallback(async () => {
    const response = await fetch("/api/workspaces/projects", { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    const items = await response.json() as Project[];
    setProjects(items);
    setProjectId(current => current && items.some(x => x.id === current) ? current : items[0]?.id ?? "");
  }, []);

  const loadPipelines = useCallback(async (selectedProject: string) => {
    if (!selectedProject) { setPipelines([]); return; }
    const response = await fetch(`/api/dataops/pipelines?projectId=${encodeURIComponent(selectedProject)}`, { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    setPipelines(await response.json() as Pipeline[]);
  }, []);

  useEffect(() => {
    let active = true;
    (async () => {
      try { await loadProjects(); }
      catch (cause) { if (active) setError(cause instanceof Error ? cause.message : "Unable to load projects."); }
      finally { if (active) setLoading(false); }
    })();
    return () => { active = false; };
  }, [loadProjects]);

  useEffect(() => { if (projectId) loadPipelines(projectId).catch(cause => setError(cause instanceof Error ? cause.message : "Unable to load pipelines.")); }, [projectId, loadPipelines]);
  useEffect(() => { setDefinition(sampleDefinition(provider, sourceSecret, targetSecret)); }, [provider, sourceSecret, targetSecret]);

  const latestByPipeline = useMemo(() => {
    const latest = new Map<string, Pipeline>();
    for (const item of pipelines) {
      const current = latest.get(item.slug);
      if (!current || item.version > current.version) latest.set(item.slug, item);
    }
    return [...latest.values()];
  }, [pipelines]);

  const createProject = async () => {
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/workspaces/projects", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ name: "DataOps Workspace", slug: "dataops-workspace", description: "Multi-cloud data pipeline engineering workspace." }) });
      if (!response.ok) throw new Error(await readError(response));
      await loadProjects();
      setMessage("DataOps project created.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Project creation failed."); }
    finally { setBusy(false); }
  };

  const validate = async () => {
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/dataops/pipelines/validate", { method: "POST", headers: { "content-type": "application/json" }, body: definition });
      if (!response.ok) throw new Error(await readError(response));
      const result = await response.json();
      setMessage(`Definition validated for ${result.provider.toUpperCase()} ${result.pipelineType} pipeline.`);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Validation failed."); }
    finally { setBusy(false); }
  };

  const createVersion = async () => {
    if (!projectId) return;
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/dataops/pipelines", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ projectId, slug, name, version: Number(version), definitionJson: definition }) });
      if (!response.ok) throw new Error(await readError(response));
      const created = await response.json() as Pipeline;
      await loadPipelines(projectId);
      setMessage(`Saved immutable pipeline version ${created.slug} v${created.version}.`);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Pipeline version could not be saved."); }
    finally { setBusy(false); }
  };

  return <div className="ep-content">
    <div className="ep-welcome"><div><div className="ep-eyebrow"><i/> DATAOPS / PIPELINE ENGINEERING</div><h1>DataOps workspace<span className="ep-green">.</span></h1><p>Build versioned batch pipelines across Azure, AWS and GCP. This first slice persists validated definitions; runtime execution and cloud deployment are not enabled yet.</p></div><span className="ep-badge">API-backed foundation</span></div>
    {error && <div className="ep-panel" role="alert"><strong>Request issue</strong><p>{error}</p></div>}
    {message && <div className="ep-panel" role="status"><p>{message}</p></div>}
    {loading ? <section className="ep-panel">Loading tenant projects…</section> : !projects.length ? <section className="ep-panel"><h2>Create your first DataOps project</h2><p>A project is the tenant-scoped boundary for pipeline definitions and environment promotion.</p><button className="ep-primary" disabled={busy} onClick={createProject}>{busy ? "Creating…" : "Create DataOps project"}</button></section> : <>
      <section className="ep-panel">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">PROJECT SCOPE</span><h2>Pipeline registry</h2></div><span className="ep-badge">{pipelines.length} versions</span></div>
        <label className="ep-field">Project<select className="ep-inline-input" value={projectId} onChange={e => setProjectId(e.target.value)}>{projects.map(project => <option key={project.id} value={project.id}>{project.name}</option>)}</select></label>
        <div className="ep-table-wrap"><table className="ep-table"><thead><tr><th>PIPELINE</th><th>VERSION</th><th>PROVIDER</th><th>TYPE</th><th>VALIDATION</th><th>SHA-256</th></tr></thead><tbody>{latestByPipeline.map(item => <tr key={item.id}><td>{item.name}</td><td>v{item.version}</td><td>{item.provider.toUpperCase()}</td><td>{item.pipelineType}</td><td><span className="ep-badge success">{item.validationStatus}</span></td><td><code>{item.definitionSha256.slice(0, 12)}…</code></td></tr>)}{!latestByPipeline.length && <tr><td colSpan={6}>No saved pipeline versions yet.</td></tr>}</tbody></table></div>
        <div className="ep-panel-footer"><span>Immutable versions are listed from the API.</span><button className="ep-text-button" onClick={() => loadPipelines(projectId)}>Refresh ↻</button></div>
      </section>
      <section className="ep-panel">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">VERSIONED DEFINITION</span><h2>Create a pipeline version</h2></div><span className="ep-badge">v1 schema</span></div>
        <div className="ep-form-grid">
          <label className="ep-field">Pipeline name<input className="ep-inline-input" value={name} onChange={e => setName(e.target.value)} /></label>
          <label className="ep-field">Slug<input className="ep-inline-input" value={slug} onChange={e => setSlug(e.target.value)} /></label>
          <label className="ep-field">Version<input className="ep-inline-input" type="number" min="1" max="100000" value={version} onChange={e => setVersion(e.target.value)} /></label>
          <label className="ep-field">Cloud provider<select className="ep-inline-input" value={provider} onChange={e => setProvider(e.target.value)}><option value="azure">Azure</option><option value="aws">AWS</option><option value="gcp">Google Cloud</option></select></label>
          <label className="ep-field">Source secret reference<input className="ep-inline-input" value={sourceSecret} onChange={e => setSourceSecret(e.target.value)} /></label>
          <label className="ep-field">Destination secret reference<input className="ep-inline-input" value={targetSecret} onChange={e => setTargetSecret(e.target.value)} /></label>
        </div>
        <label className="ep-field">Pipeline definition JSON<textarea className="ep-textarea" rows={18} spellCheck={false} value={definition} onChange={e => setDefinition(e.target.value)} /></label>
        <div className="ep-panel-footer"><span>Credentials are rejected in the definition; use platform-managed secret references.</span><div className="ep-actions"><button className="ep-secondary" disabled={busy} onClick={validate}>Validate definition</button><button className="ep-primary" disabled={busy || !projectId} onClick={createVersion}>{busy ? "Saving…" : "Save immutable version"} ↗</button></div></div>
      </section>
    </>}
    <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">SECRET BINDINGS</span><h2>Tenant secret references</h2></div></div><p>Pipeline creation verifies both references exist in the current tenant's encrypted secret vault. Create or rotate values through the platform Secrets workspace; raw credentials are never stored in a pipeline definition.</p></section>
    <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">DELIVERY ROADMAP</span><h2>Next capabilities</h2></div></div><div className="ep-capabilities"><span>Data contracts</span><span>Quality execution</span><span>Immutable artifacts</span><span>OIDC deployments</span><span>GitHub Actions</span><span>Azure DevOps</span><span>Prometheus</span><span>Grafana</span></div><p>Provider execution adapters, durable pipeline runs, isolated Terraform state and production approvals are separate implementation stages; this workspace does not simulate those operations.</p></section>
  </div>;
}
