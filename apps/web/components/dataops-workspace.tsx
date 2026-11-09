"use client";

import { useCallback, useEffect, useMemo, useState } from "react";

type Project = { id: string; name: string; slug: string };
type SecretMeta = { id: string; name: string; keyVersion: number };
type Pipeline = { id: string; projectId: string; slug: string; name: string; version: number; provider: string; pipelineType: string; definitionSha256: string; validationStatus: string; createdAtUtc: string };
type Environment = { id: string; projectId: string; slug: string; name: string; tier: string; status: string };
type DeploymentTarget = { id: string; projectId: string; environmentId: string; name: string; provider: string; ciProvider: string; stateBackend: string; stateKey: string; requireApproval: boolean };
type PipelineRun = { id: string; pipelineVersionId: string; environmentId: string; status: string; attempts: number; rowsRead: number; rowsWritten: number; qualityResultsJson: string; error?: string | null; createdAtUtc: string; startedAtUtc?: string | null; completedAtUtc?: string | null };
type ApiError = { title?: string; errors?: Record<string, string[]>; error?: string };

const sampleDefinition = (provider: string, sourceSecret: string, targetSecret: string) => JSON.stringify({
  schemaVersion: "1.0", provider, pipelineType: "batch",
  source: { connector: "postgres", dataset: "sales.orders", secretRef: sourceSecret },
  transformations: [{ id: "normalize-orders", type: "sql", query: "select * from sales.orders" }],
  destination: { connector: "postgres", dataset: "analytics.orders", secretRef: targetSecret },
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
  const [environments, setEnvironments] = useState<Environment[]>([]);
  const [deploymentTargets, setDeploymentTargets] = useState<DeploymentTarget[]>([]);
  const [selectedPipelineId, setSelectedPipelineId] = useState("");
  const [pipelineRuns, setPipelineRuns] = useState<PipelineRun[]>([]);
  const [environmentId, setEnvironmentId] = useState("");
  const [targetName, setTargetName] = useState("data-platform-dev");
  const [targetProvider, setTargetProvider] = useState("azure");
  const [ciProvider, setCiProvider] = useState("github-actions");
  const [oidcIssuer, setOidcIssuer] = useState("https://token.actions.githubusercontent.com");
  const [oidcSubject, setOidcSubject] = useState("repo:owner/repository:environment:dev");
  const [oidcAudience, setOidcAudience] = useState("api://AzureADTokenExchange");
  const [secrets, setSecrets] = useState<SecretMeta[]>([]);
  const [newSecretName, setNewSecretName] = useState("");
  const [newSecretValue, setNewSecretValue] = useState("");
  const [slug, setSlug] = useState("daily-orders");
  const [name, setName] = useState("Daily orders");
  const [version, setVersion] = useState("1");
  const [provider, setProvider] = useState("azure");
  const [sourceSecret, setSourceSecret] = useState("");
  const [targetSecret, setTargetSecret] = useState("");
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

  const loadSecrets = useCallback(async () => {
    const response = await fetch("/api/secrets/", { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    const items = await response.json() as SecretMeta[];
    setSecrets(items);
    setSourceSecret(current => current || items[0]?.name || "");
    setTargetSecret(current => current || items[1]?.name || items[0]?.name || "");
  }, []);

  const loadEnvironments = useCallback(async (selectedProject: string) => {
    if (!selectedProject) { setEnvironments([]); setEnvironmentId(""); return; }
    const response = await fetch("/api/workspaces/projects/" + encodeURIComponent(selectedProject) + "/environments", { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    const items = await response.json() as Environment[];
    setEnvironments(items.filter(x => x.status === "active"));
    setEnvironmentId(current => current && items.some(x => x.id === current && x.status === "active") ? current : items.find(x => x.status === "active")?.id ?? "");
  }, []);

  const loadDeploymentTargets = useCallback(async (selectedProject: string) => {
    if (!selectedProject) { setDeploymentTargets([]); return; }
    const response = await fetch("/api/dataops/deployment-targets?projectId=" + encodeURIComponent(selectedProject), { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    setDeploymentTargets(await response.json() as DeploymentTarget[]);
  }, []);

  const loadPipelines = useCallback(async (selectedProject: string) => {
    if (!selectedProject) { setPipelines([]); return; }
    const response = await fetch(`/api/dataops/pipelines?projectId=${encodeURIComponent(selectedProject)}`, { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    const items = await response.json() as Pipeline[];
    setPipelines(items);
    setSelectedPipelineId(current => current && items.some(x => x.id === current) ? current : items[0]?.id ?? "");
  }, []);

  useEffect(() => {
    let active = true;
    (async () => {
      try { await Promise.all([loadProjects(), loadSecrets()]); }
      catch (cause) { if (active) setError(cause instanceof Error ? cause.message : "Unable to load projects."); }
      finally { if (active) setLoading(false); }
    })();
    return () => { active = false; };
  }, [loadProjects, loadSecrets]);

  useEffect(() => {
    if (!projectId) return;
    Promise.all([loadPipelines(projectId), loadEnvironments(projectId), loadDeploymentTargets(projectId)])
      .catch(cause => setError(cause instanceof Error ? cause.message : "Unable to load DataOps project resources."));
  }, [projectId, loadPipelines, loadEnvironments, loadDeploymentTargets]);
  useEffect(() => {
    if (ciProvider === "github-actions") {
      setOidcIssuer("https://token.actions.githubusercontent.com");
      setOidcSubject("repo:owner/repository:environment:dev");
    } else {
      setOidcIssuer("https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0");
      setOidcSubject("https://dev.azure.com/organization/sc/SERVICE_CONNECTION_ID");
    }
  }, [ciProvider]);
  useEffect(() => {
    setOidcAudience(targetProvider === "aws" ? (ciProvider === "azure-devops" ? "api://AzureADTokenExchange" : "sts.amazonaws.com") :
      ciProvider === "azure-devops" && targetProvider === "gcp" ? "fb60f99c-7a34-4190-8149-302f77469936" :
      ciProvider === "azure-devops" && targetProvider === "azure" ? "api://AzureADTokenExchange" :
      targetProvider === "azure" ? "api://AzureADTokenExchange" :
      "//iam.googleapis.com/projects/PROJECT_NUMBER/locations/global/workloadIdentityPools/POOL/providers/PROVIDER");
  }, [targetProvider, ciProvider]);
  useEffect(() => {
    if (!selectedPipelineId) { setPipelineRuns([]); return; }
    fetch("/api/dataops/pipelines/" + selectedPipelineId + "/runs", { cache: "no-store" })
      .then(async response => {
        if (!response.ok) throw new Error(await readError(response));
        setPipelineRuns(await response.json() as PipelineRun[]);
      })
      .catch(cause => setError(cause instanceof Error ? cause.message : "Unable to load pipeline runs."));
  }, [selectedPipelineId]);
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

  const createSecret = async () => {
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/secrets/", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ name: newSecretName, value: newSecretValue }) });
      if (!response.ok) throw new Error(await readError(response));
      const created = await response.json() as SecretMeta;
      await loadSecrets();
      setSourceSecret(current => current || created.name);
      setTargetSecret(current => current || created.name);
      setNewSecretName(""); setNewSecretValue("");
      setMessage(`Encrypted tenant secret '${created.name}' created.`);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Secret could not be created."); }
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

  const createPipelineRun = async () => {
    if (!selectedPipelineId || !environmentId) return;
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/dataops/pipelines/" + selectedPipelineId + "/runs", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ environmentId, idempotencyKey: crypto.randomUUID() })
      });
      if (!response.ok) throw new Error(await readError(response));
      const run = await response.json() as PipelineRun;
      const refreshed = await fetch("/api/dataops/pipelines/" + selectedPipelineId + "/runs", { cache: "no-store" });
      if (refreshed.ok) setPipelineRuns(await refreshed.json() as PipelineRun[]);
      setMessage("Pipeline run " + run.id.slice(0, 8) + " queued. The isolated worker will execute supported PostgreSQL connector pipelines.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Pipeline run could not be queued."); }
    finally { setBusy(false); }
  };

  const runAction = async (runId: string, action: "cancel" | "retry") => {
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/dataops/runs/" + runId + "/" + action, { method: "POST" });
      if (!response.ok) throw new Error(await readError(response));
      if (selectedPipelineId) {
        const refreshed = await fetch("/api/dataops/pipelines/" + selectedPipelineId + "/runs", { cache: "no-store" });
        if (refreshed.ok) setPipelineRuns(await refreshed.json() as PipelineRun[]);
      }
      setMessage("Pipeline run " + action + " request accepted.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Pipeline run action failed."); }
    finally { setBusy(false); }
  };

  const createDeploymentTarget = async () => {
    if (!projectId || !environmentId) return;
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/dataops/deployment-targets", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ projectId, environmentId, name: targetName, provider: targetProvider, ciProvider, oidcIssuer, oidcSubject, oidcAudience })
      });
      if (!response.ok) throw new Error(await readError(response));
      await loadDeploymentTargets(projectId);
      setMessage("Deployment target registered. Configure matching cloud trust before enabling CI deployment.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Deployment target could not be created."); }
    finally { setBusy(false); }
  };

  return <div className="ep-content">
    <div className="ep-welcome"><div><div className="ep-eyebrow"><i/> DATAOPS / PIPELINE ENGINEERING</div><h1>DataOps workspace<span className="ep-green">.</span></h1><p>Build versioned batch pipelines across Azure, AWS and GCP provider contexts. Queue PostgreSQL-compatible batch runs and monitor worker execution; provider-native connectors and cloud deployment remain in progress.</p></div><span className="ep-badge">PostgreSQL execution</span></div>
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
          <label className="ep-field">Source secret reference<select className="ep-inline-input" value={sourceSecret} onChange={e => setSourceSecret(e.target.value)}><option value="">Select a tenant secret</option>{secrets.map(secret => <option key={secret.id} value={secret.name}>{secret.name}</option>)}</select></label>
          <label className="ep-field">Destination secret reference<select className="ep-inline-input" value={targetSecret} onChange={e => setTargetSecret(e.target.value)}><option value="">Select a tenant secret</option>{secrets.map(secret => <option key={secret.id} value={secret.name}>{secret.name}</option>)}</select></label>
        </div>
        <label className="ep-field">Pipeline definition JSON<textarea className="ep-textarea" rows={18} spellCheck={false} value={definition} onChange={e => setDefinition(e.target.value)} /></label>
        <div className="ep-panel-footer"><span>Credentials are rejected in the definition; use platform-managed secret references.</span><div className="ep-actions"><button className="ep-secondary" disabled={busy} onClick={validate}>Validate definition</button><button className="ep-primary" disabled={busy || !projectId} onClick={createVersion}>{busy ? "Saving…" : "Save immutable version"} ↗</button></div></div>
      </section>

      <section className="ep-panel">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">BATCH EXECUTION</span><h2>Pipeline runs</h2></div><div className="ep-actions"><span className="ep-badge">{pipelineRuns.length} recent runs</span><button className="ep-text-button" disabled={!selectedPipelineId} onClick={async () => { const response = await fetch("/api/dataops/pipelines/" + selectedPipelineId + "/runs", { cache: "no-store" }); if (response.ok) setPipelineRuns(await response.json() as PipelineRun[]); }}>Refresh ↻</button></div></div>
        <div className="ep-form-grid">
          <label className="ep-field">Pipeline<select className="ep-inline-input" value={selectedPipelineId} onChange={e => setSelectedPipelineId(e.target.value)}><option value="">Select a pipeline version</option>{latestByPipeline.map(item => <option key={item.id} value={item.id}>{item.name} v{item.version}</option>)}</select></label>
          <label className="ep-field">Target environment<select className="ep-inline-input" value={environmentId} onChange={e => setEnvironmentId(e.target.value)}><option value="">Select environment</option>{environments.map(env => <option key={env.id} value={env.id}>{env.name} ({env.tier})</option>)}</select></label>
        </div>
        <div className="ep-panel-footer"><span>PostgreSQL-compatible source and destination adapters only. Production execution is blocked pending approval integration.</span><button className="ep-primary" disabled={busy || !selectedPipelineId || !environmentId} onClick={createPipelineRun}>Queue pipeline run ↗</button></div>
        <div className="ep-table-wrap"><table className="ep-table"><thead><tr><th>RUN</th><th>STATUS</th><th>ATTEMPTS</th><th>ROWS READ / WRITTEN</th><th>CREATED</th><th>ACTION</th></tr></thead><tbody>
          {pipelineRuns.map(run => <tr key={run.id}><td><code>{run.id.slice(0, 8)}</code></td><td><span className="ep-badge">{run.status}</span></td><td>{run.attempts}</td><td>{run.rowsRead.toLocaleString()} / {run.rowsWritten.toLocaleString()}</td><td>{new Date(run.createdAtUtc).toLocaleString()}</td><td>{run.status === "running" || run.status === "queued" || run.status === "cancel_requested" ? <button className="ep-text-button" disabled={busy} onClick={() => runAction(run.id, "cancel")}>Cancel</button> : run.status === "failed" ? <button className="ep-text-button" disabled={busy} onClick={() => runAction(run.id, "retry")}>Retry</button> : "—"}</td></tr>)}
          {!pipelineRuns.length && <tr><td colSpan={6}>No pipeline runs yet.</td></tr>}
        </tbody></table></div>
        {pipelineRuns.some(run => run.error) && <div className="ep-capabilities">{pipelineRuns.filter(run => run.error).slice(0, 3).map(run => <span key={run.id}>{run.id.slice(0, 8)}: {run.error}</span>)}</div>}
      </section>
      <section className="ep-panel">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">MULTI-ENVIRONMENT DELIVERY</span><h2>Cloud deployment targets</h2></div><span className="ep-badge">{deploymentTargets.length} targets</span></div>
        <p>Register exact CI workload identity claims and isolated remote-state namespaces. This does not create cloud roles, state storage or deployments.</p>
        <div className="ep-table-wrap"><table className="ep-table"><thead><tr><th>TARGET</th><th>ENVIRONMENT</th><th>CLOUD</th><th>CI PROVIDER</th><th>STATE</th><th>GATE</th></tr></thead><tbody>
          {deploymentTargets.map(target => <tr key={target.id}><td>{target.name}</td><td>{environments.find(x => x.id === target.environmentId)?.name ?? target.environmentId.slice(0, 8)}</td><td>{target.provider.toUpperCase()}</td><td>{target.ciProvider}</td><td>{target.stateBackend}</td><td>{target.requireApproval ? <span className="ep-badge warning">Approval required</span> : <span className="ep-badge success">Standard</span>}</td></tr>)}
          {!deploymentTargets.length && <tr><td colSpan={6}>No deployment targets registered for this project.</td></tr>}
        </tbody></table></div>
        <div className="ep-form-grid">
          <label className="ep-field">Target name<input className="ep-inline-input" value={targetName} onChange={e => setTargetName(e.target.value)} /></label>
          <label className="ep-field">Environment<select className="ep-inline-input" value={environmentId} onChange={e => setEnvironmentId(e.target.value)}><option value="">Select environment</option>{environments.map(env => <option key={env.id} value={env.id}>{env.name} ({env.tier})</option>)}</select></label>
          <label className="ep-field">Cloud provider<select className="ep-inline-input" value={targetProvider} onChange={e => setTargetProvider(e.target.value)}><option value="azure">Azure</option><option value="aws">AWS</option><option value="gcp">Google Cloud</option></select></label>
          <label className="ep-field">CI provider<select className="ep-inline-input" value={ciProvider} onChange={e => setCiProvider(e.target.value)}><option value="github-actions">GitHub Actions</option><option value="azure-devops">Azure DevOps</option></select></label>
          <label className="ep-field">OIDC issuer<input className="ep-inline-input" value={oidcIssuer} onChange={e => setOidcIssuer(e.target.value)} /></label>
          <label className="ep-field">OIDC subject (no wildcards)<input className="ep-inline-input" value={oidcSubject} onChange={e => setOidcSubject(e.target.value)} /></label>
          <label className="ep-field">OIDC audience<input className="ep-inline-input" value={oidcAudience} onChange={e => setOidcAudience(e.target.value)} /></label>
        </div>
        <div className="ep-panel-footer"><span>Production environments require approval metadata; cloud trust and remote-state bootstrap remain owner-configured.</span><button className="ep-primary" disabled={busy || !projectId || !environmentId || !targetName.trim()} onClick={createDeploymentTarget}>Register deployment target ↗</button></div>
      </section>
    </>}
    <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">SECRET VAULT</span><h2>Tenant connector credentials</h2></div><span className="ep-badge">{secrets.length} secret references</span></div><p>PostgreSQL connection strings are encrypted by the platform secret vault. Pipeline definitions store only secret names; raw values are never copied into pipeline JSON.</p><div className="ep-form-grid"><label className="ep-field">New secret name<input className="ep-inline-input" value={newSecretName} onChange={e => setNewSecretName(e.target.value)} placeholder="warehouse-source" /></label><label className="ep-field">PostgreSQL connection string<input className="ep-inline-input" type="password" autoComplete="new-password" value={newSecretValue} onChange={e => setNewSecretValue(e.target.value)} placeholder="Host=db;Database=warehouse;Username=..." /></label></div><div className="ep-panel-footer"><span>Values are sent only to the encrypted secret API.</span><button className="ep-secondary" disabled={busy || !newSecretName.trim() || !newSecretValue} onClick={createSecret}>Create encrypted secret</button></div></section>
    <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">DELIVERY ROADMAP</span><h2>Next capabilities</h2></div></div><div className="ep-capabilities"><span>Provider-native connectors</span><span>Schedules and DAGs</span><span>Data contracts</span><span>Lineage and catalogue</span><span>Remote-state bootstrap</span><span>CI deployment templates</span><span>Production approvals</span><span>Alert routing</span></div><p>PostgreSQL batch execution, tenant-scoped deployment targets and local Prometheus/Grafana dashboards are implemented. The capabilities above remain in progress; this workspace does not simulate them.</p></section>
  </div>;
}
