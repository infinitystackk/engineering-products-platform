"use client";

import { useCallback, useEffect, useState } from "react";

type Project = { id: string; name: string; slug: string };
type Environment = { id: string; name: string; tier: string; status: string };
type Artifact = { id: string; name: string; version: string; sha256: string; byteLength: number };
type Model = { id: string; projectId: string; artifactId: string; slug: string; name: string; version: number; framework: string; task: string; modelFormat: string; artifactSha256: string; createdAtUtc: string };
type Evaluation = { id: string; modelVersionId: string; reportArtifactId: string; datasetFingerprint: string; evaluator: string; metricsJson: string; status: string; createdAtUtc: string };
type Promotion = { id: string; modelVersionId: string; environmentId: string; stage: string; status: string; createdAtUtc: string };
type ApiError = { title?: string; errors?: Record<string, string[]>; error?: string };

async function readError(response: Response) {
  try {
    const body = await response.json() as ApiError;
    return Object.values(body.errors ?? {}).flat().join(" ") || body.error || body.title || `Request failed (${response.status}).`;
  } catch { return `Request failed (${response.status}).`; }
}

export default function MLOpsWorkspace() {
  const [projects, setProjects] = useState<Project[]>([]);
  const [projectId, setProjectId] = useState("");
  const [environments, setEnvironments] = useState<Environment[]>([]);
  const [artifacts, setArtifacts] = useState<Artifact[]>([]);
  const [models, setModels] = useState<Model[]>([]);
  const [selectedModelId, setSelectedModelId] = useState("");
  const [evaluations, setEvaluations] = useState<Evaluation[]>([]);
  const [promotions, setPromotions] = useState<Promotion[]>([]);
  const [name, setName] = useState("Fraud detection");
  const [slug, setSlug] = useState("fraud-detection");
  const [version, setVersion] = useState("1");
  const [framework, setFramework] = useState("pytorch");
  const [task, setTask] = useState("classification");
  const [modelFormat, setModelFormat] = useState("pytorch");
  const [metadata, setMetadata] = useState('{"pythonVersion":"3.12","trainingCodeRevision":"replace-with-git-sha","inputSchema":"v1"}');
  const [modelFile, setModelFile] = useState<File | null>(null);
  const [reportFile, setReportFile] = useState<File | null>(null);
  const [datasetFingerprint, setDatasetFingerprint] = useState("");
  const [evaluator, setEvaluator] = useState("ml-evaluation-suite/1.0");
  const [metrics, setMetrics] = useState('{"accuracy":0.94,"precision":0.92,"recall":0.91,"f1":0.915}');
  const [environmentId, setEnvironmentId] = useState("");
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

  const loadArtifacts = useCallback(async () => {
    const response = await fetch("/api/artifacts", { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    setArtifacts(await response.json() as Artifact[]);
  }, []);

  const loadModels = useCallback(async (selectedProject: string) => {
    if (!selectedProject) { setModels([]); setSelectedModelId(""); return; }
    const response = await fetch("/api/mlops/models?projectId=" + encodeURIComponent(selectedProject), { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    const items = await response.json() as Model[];
    setModels(items);
    setSelectedModelId(current => current && items.some(x => x.id === current) ? current : items[0]?.id ?? "");
  }, []);

  const loadEnvironments = useCallback(async (selectedProject: string) => {
    if (!selectedProject) { setEnvironments([]); setEnvironmentId(""); return; }
    const response = await fetch("/api/workspaces/projects/" + encodeURIComponent(selectedProject) + "/environments", { cache: "no-store" });
    if (!response.ok) throw new Error(await readError(response));
    const items = (await response.json() as Environment[]).filter(x => x.status === "active");
    setEnvironments(items);
    setEnvironmentId(current => current && items.some(x => x.id === current) ? current : items[0]?.id ?? "");
  }, []);

  const loadModelEvidence = useCallback(async (modelId: string) => {
    if (!modelId) { setEvaluations([]); setPromotions([]); return; }
    const [evalResponse, promotionResponse] = await Promise.all([
      fetch("/api/mlops/models/" + modelId + "/evaluations", { cache: "no-store" }),
      fetch("/api/mlops/models/" + modelId + "/promotions", { cache: "no-store" })
    ]);
    if (!evalResponse.ok) throw new Error(await readError(evalResponse));
    if (!promotionResponse.ok) throw new Error(await readError(promotionResponse));
    setEvaluations(await evalResponse.json() as Evaluation[]);
    setPromotions(await promotionResponse.json() as Promotion[]);
  }, []);

  useEffect(() => {
    let active = true;
    (async () => {
      try { await Promise.all([loadProjects(), loadArtifacts()]); }
      catch (cause) { if (active) setError(cause instanceof Error ? cause.message : "Unable to load MLOps resources."); }
      finally { if (active) setLoading(false); }
    })();
    return () => { active = false; };
  }, [loadProjects, loadArtifacts]);

  useEffect(() => {
    if (!projectId) return;
    Promise.all([loadModels(projectId), loadEnvironments(projectId)])
      .catch(cause => setError(cause instanceof Error ? cause.message : "Unable to load project resources."));
  }, [projectId, loadModels, loadEnvironments]);

  useEffect(() => {
    loadModelEvidence(selectedModelId).catch(cause => setError(cause instanceof Error ? cause.message : "Unable to load model evidence."));
  }, [selectedModelId, loadModelEvidence]);

  const createProject = async () => {
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/workspaces/projects", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ name: "MLOps Model Lifecycle", description: "Model registry, evaluation evidence and environment promotions." }) });
      if (!response.ok) throw new Error(await readError(response));
      const project = await response.json() as Project;
      await loadProjects();
      setProjectId(project.id);
      setMessage("MLOps project created.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Unable to create project."); }
    finally { setBusy(false); }
  };

  const uploadArtifact = async (file: File, artifactName: string, artifactVersion: string) => {
    const form = new FormData();
    form.set("name", artifactName);
    form.set("version", artifactVersion);
    form.set("file", file);
    const response = await fetch("/api/artifacts", { method: "POST", body: form });
    if (!response.ok) throw new Error(await readError(response));
    return await response.json() as Artifact;
  };

  const registerModel = async () => {
    if (!projectId || !modelFile) { setError("Choose a project and a model artifact file."); return; }
    setBusy(true); setError(""); setMessage("");
    try {
      const artifact = await uploadArtifact(modelFile, slug + "-model", version);
      const response = await fetch("/api/mlops/models", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ projectId, artifactId: artifact.id, slug, name, version: Number(version), framework, task, modelFormat, metadataJson: metadata })
      });
      if (!response.ok) throw new Error(await readError(response));
      setMessage("Immutable model version registered. Artifact SHA-256: " + artifact.sha256);
      setModelFile(null);
      await Promise.all([loadModels(projectId), loadArtifacts()]);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Unable to register model."); }
    finally { setBusy(false); }
  };

  const recordEvaluation = async () => {
    if (!selectedModelId || !reportFile) { setError("Select a model version and an evaluation report file."); return; }
    setBusy(true); setError(""); setMessage("");
    try {
      const report = await uploadArtifact(reportFile, "model-evaluation-report", Date.now().toString());
      const response = await fetch("/api/mlops/models/" + selectedModelId + "/evaluations", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ reportArtifactId: report.id, datasetFingerprint, evaluator, metricsJson: metrics })
      });
      if (!response.ok) throw new Error(await readError(response));
      setMessage("Evaluation evidence recorded and linked to the immutable report artifact. Metrics are evidence only, not independently recomputed by this service.");
      setReportFile(null);
      await Promise.all([loadModelEvidence(selectedModelId), loadArtifacts()]);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Unable to record evaluation."); }
    finally { setBusy(false); }
  };

  const promoteModel = async () => {
    if (!selectedModelId || !environmentId) { setError("Choose a model version and environment."); return; }
    const environment = environments.find(x => x.id === environmentId);
    if (!environment) return;
    setBusy(true); setError(""); setMessage("");
    try {
      const response = await fetch("/api/mlops/models/" + selectedModelId + "/promotions", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ environmentId, stage: environment.tier })
      });
      if (!response.ok) throw new Error(await readError(response));
      setMessage("Model version promotion recorded for " + environment.name + ".");
      await loadModelEvidence(selectedModelId);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Unable to promote model."); }
    finally { setBusy(false); }
  };

  const selectedModel = models.find(x => x.id === selectedModelId);
  const availableArtifacts = artifacts.filter(x => x.id === selectedModel?.artifactId);
  return <div className="ep-content">
    <div className="ep-welcome"><div><div className="ep-eyebrow"><i/> MLOPS / MODEL LIFECYCLE</div><h1>MLOps workspace<span className="ep-green">.</span></h1><p>Register immutable model versions against verified platform artifacts, attach evaluation evidence and record controlled environment promotions.</p></div><span className="ep-badge">Registry foundation</span></div>
    {error && <div className="ep-panel" role="alert"><strong>Request issue</strong><p>{error}</p></div>}
    {message && <div className="ep-panel" role="status"><p>{message}</p></div>}
    {loading ? <section className="ep-panel">Loading tenant model registry…</section> : !projects.length ? <section className="ep-panel"><h2>Create your first MLOps project</h2><p>Model versions, artifact references and promotion history are scoped to this tenant project.</p><button className="ep-primary" disabled={busy} onClick={createProject}>Create MLOps project</button></section> : <>
      <section className="ep-panel">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">PROJECT SCOPE</span><h2>Model registry</h2></div><span className="ep-badge">{models.length} versions</span></div>
        <label className="ep-field">Project<select className="ep-inline-input" value={projectId} onChange={e => setProjectId(e.target.value)}>{projects.map(x => <option key={x.id} value={x.id}>{x.name}</option>)}</select></label>
        <div className="ep-table-wrap"><table className="ep-table"><thead><tr><th>MODEL</th><th>VERSION</th><th>FRAMEWORK</th><th>TASK</th><th>FORMAT</th><th>ARTIFACT SHA-256</th></tr></thead><tbody>{models.map(x => <tr key={x.id} onClick={() => setSelectedModelId(x.id)}><td><button className="ep-text-button">{x.name} · {x.slug}</button></td><td>v{x.version}</td><td>{x.framework}</td><td>{x.task}</td><td>{x.modelFormat}</td><td><code>{x.artifactSha256.slice(0, 12)}…</code></td></tr>)}</tbody></table></div>
        {!models.length && <p>No model versions registered yet.</p>}
      </section>
      <div className="ep-main-grid">
        <section className="ep-panel">
          <div className="ep-panel-head"><div><span className="ep-eyebrow">MODEL ARTIFACT</span><h2>Register version</h2></div></div>
          <label className="ep-field">Model name<input className="ep-inline-input" value={name} onChange={e => setName(e.target.value)} /></label>
          <label className="ep-field">Model slug<input className="ep-inline-input" value={slug} onChange={e => setSlug(e.target.value)} /></label>
          <label className="ep-field">Version<input className="ep-inline-input" type="number" min="1" value={version} onChange={e => setVersion(e.target.value)} /></label>
          <label className="ep-field">Framework<select className="ep-inline-input" value={framework} onChange={e => setFramework(e.target.value)}>{["pytorch","tensorflow","scikit-learn","xgboost","onnx","custom"].map(x => <option key={x}>{x}</option>)}</select></label>
          <label className="ep-field">Task<select className="ep-inline-input" value={task} onChange={e => setTask(e.target.value)}>{["classification","regression","forecasting","computer-vision","nlp","embedding","other"].map(x => <option key={x}>{x}</option>)}</select></label>
          <label className="ep-field">Model format<select className="ep-inline-input" value={modelFormat} onChange={e => setModelFormat(e.target.value)}>{["pytorch","onnx","tensorflow-savedmodel","joblib","safetensors","xgboost-json","custom"].map(x => <option key={x}>{x}</option>)}</select></label>
          <label className="ep-field">Model artifact file<input className="ep-inline-input" type="file" onChange={e => setModelFile(e.target.files?.[0] ?? null)} /></label>
          <label className="ep-field">Reproducibility metadata JSON<textarea className="ep-textarea" value={metadata} onChange={e => setMetadata(e.target.value)} /></label>
          <button className="ep-primary ep-full" disabled={busy || !modelFile || !projectId} onClick={registerModel}>{busy ? "Working…" : "Upload artifact and register version"}</button>
          <p className="ep-disclaimer">Artifacts are stored in the shared tenant registry. Versions are immutable and capture the artifact SHA-256. Training is not run by this registry.</p>
        </section>
        <section className="ep-panel">
          <div className="ep-panel-head"><div><span className="ep-eyebrow">EVALUATION EVIDENCE</span><h2>Record evaluation</h2></div><span className="ep-badge">{evaluations.length} reports</span></div>
          <label className="ep-field">Model version<select className="ep-inline-input" value={selectedModelId} onChange={e => setSelectedModelId(e.target.value)}><option value="">Select model</option>{models.map(x => <option key={x.id} value={x.id}>{x.slug} · v{x.version}</option>)}</select></label>
          <label className="ep-field">Evaluation report file<input className="ep-inline-input" type="file" onChange={e => setReportFile(e.target.files?.[0] ?? null)} /></label>
          <label className="ep-field">Dataset SHA-256<input className="ep-inline-input" value={datasetFingerprint} onChange={e => setDatasetFingerprint(e.target.value)} placeholder="64-character dataset fingerprint" /></label>
          <label className="ep-field">Evaluator and version<input className="ep-inline-input" value={evaluator} onChange={e => setEvaluator(e.target.value)} /></label>
          <label className="ep-field">Metrics JSON<textarea className="ep-textarea" value={metrics} onChange={e => setMetrics(e.target.value)} /></label>
          <button className="ep-primary ep-full" disabled={busy || !selectedModelId || !reportFile} onClick={recordEvaluation}>Upload report and record evidence</button>
          <div className="ep-table-wrap"><table className="ep-table"><thead><tr><th>EVALUATOR</th><th>STATUS</th><th>DATASET</th></tr></thead><tbody>{evaluations.map(x => <tr key={x.id}><td>{x.evaluator}</td><td><span className="ep-badge">{x.status}</span></td><td><code>{x.datasetFingerprint.slice(0, 10)}…</code></td></tr>)}</tbody></table></div>
          <p className="ep-disclaimer">Evaluation reports and numeric metrics are recorded as supplied evidence. This service does not execute model inference or independently certify metric values.</p>
        </section>
      </div>
      <section className="ep-panel">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">ENVIRONMENT LIFECYCLE</span><h2>Promotion history</h2></div><span className="ep-badge">{promotions.length} records</span></div>
        <div className="ep-actions"><label className="ep-field">Environment<select className="ep-inline-input" value={environmentId} onChange={e => setEnvironmentId(e.target.value)}><option value="">Select environment</option>{environments.map(x => <option key={x.id} value={x.id}>{x.name} · {x.tier}</option>)}</select></label><button className="ep-primary" disabled={busy || !selectedModelId || !environmentId || environments.find(x => x.id === environmentId)?.tier === "production"} onClick={promoteModel}>Record promotion</button></div>
        <div className="ep-table-wrap"><table className="ep-table"><thead><tr><th>STAGE</th><th>ENVIRONMENT</th><th>STATUS</th><th>CREATED</th></tr></thead><tbody>{promotions.map(x => <tr key={x.id}><td>{x.stage}</td><td>{environments.find(e => e.id === x.environmentId)?.name ?? x.environmentId}</td><td>{x.status}</td><td>{new Date(x.createdAtUtc).toLocaleString()}</td></tr>)}</tbody></table></div>
        <p className="ep-disclaimer">Production promotion remains blocked pending shared approval, workload identity deployment and model-serving integration. No training or inference is simulated.</p>
      </section>
    </>}
  </div>;
}
