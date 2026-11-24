"use client";

import { useCallback, useEffect, useState } from "react";

type Project = { id: string; slug: string; name: string; description: string; status: string };
type Environment = { id: string; projectId: string; slug: string; name: string; tier: string; status: string };

export default function WorkspaceContext({ onContextChange }: { onContextChange: (project: string, environment: string) => void }) {
  const [projects, setProjects] = useState<Project[]>([]);
  const [environments, setEnvironments] = useState<Environment[]>([]);
  const [projectId, setProjectId] = useState("");
  const [environmentId, setEnvironmentId] = useState("");
  const [session, setSession] = useState<"checking" | "signed-in" | "signed-out" | "unavailable">("checking");
  const [managing, setManaging] = useState(false);
  const [confirmArchive, setConfirmArchive] = useState<"project" | "environment" | null>(null);
  const [projectName, setProjectName] = useState("");
  const [projectSlug, setProjectSlug] = useState("");
  const [environmentName, setEnvironmentName] = useState("");
  const [environmentTier, setEnvironmentTier] = useState("development");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  const loadProjects = useCallback(async (preferredId?: string) => {
    const response = await fetch("/api/workspaces/projects", { cache: "no-store" });
    if (response.status === 401) { setSession("signed-out"); return; }
    if (!response.ok) { setSession("unavailable"); return; }
    const result = await response.json() as Project[];
    setProjects(result);
    setSession("signed-in");
    const nextId = (preferredId && result.some(x => x.id === preferredId) ? preferredId : projectId && result.some(x => x.id === projectId) ? projectId : result[0]?.id) ?? "";
    setProjectId(nextId);
    if (!nextId) { setEnvironments([]); setEnvironmentId(""); onContextChange("No project", "No environment"); }
  }, [onContextChange, projectId]);

  useEffect(() => {
    let active = true;
    fetch("/api/workspaces/projects", { cache: "no-store" })
      .then(async response => {
        if (response.status === 401) { if (active) setSession("signed-out"); return null; }
        if (!response.ok) throw new Error("Workspace service is unavailable.");
        return await response.json() as Project[];
      })
      .then(result => {
        if (!active || !result) return;
        setProjects(result);
        setSession("signed-in");
        const selected = result[0];
        if (selected) setProjectId(selected.id);
        else onContextChange("No project", "No environment");
      })
      .catch(() => { if (active) setSession("unavailable"); });
    return () => { active = false; };
  }, [onContextChange]);

  useEffect(() => {
    if (!projectId || session !== "signed-in") return;
    let active = true;
    fetch(`/api/workspaces/projects/${projectId}/environments`, { cache: "no-store" })
      .then(async response => {
        if (!response.ok) throw new Error("Could not load project environments.");
        return await response.json() as Environment[];
      })
      .then(result => {
        if (!active) return;
        setEnvironments(result);
        const selected = result.find(x => x.id === environmentId) ?? result[0];
        setEnvironmentId(selected?.id ?? "");
        const project = projects.find(x => x.id === projectId);
        onContextChange(project?.name ?? "Project", selected?.name ?? "No environment");
      })
      .catch(() => { if (active) setError("Could not load this project's environments."); });
    return () => { active = false; };
  }, [projectId, projects, session]);

  useEffect(() => {
    if (!managing) return;
    const onKeyDown = (event: KeyboardEvent) => { if (event.key === "Escape") setManaging(false); };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [managing]);

  const selectedProject = projects.find(x => x.id === projectId);
  const selectedEnvironment = environments.find(x => x.id === environmentId);
  const demoContext = <><select aria-label="Project" disabled defaultValue="Platform Core"><option>Platform Core</option></select><select aria-label="Environment" disabled defaultValue="Development"><option>Development</option></select></>;
  const request = async (path: string, method: "POST" | "PUT", body?: object) => {
    const response = await fetch(path, { method, headers: { "content-type": "application/json" }, body: body ? JSON.stringify(body) : undefined, cache: "no-store" });
    if (!response.ok) {
      const result = await response.json().catch(() => ({})) as { error?: string; title?: string; errors?: Record<string, string[]> };
      throw new Error(result.error || result.title || Object.values(result.errors ?? {}).flat()[0] || "The workspace change could not be saved.");
    }
    return response;
  };

  const createProject = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault(); setBusy(true); setError("");
    try {
      const response = await request("/api/workspaces/projects", "POST", { name: projectName, slug: projectSlug || undefined, description: "" });
      const created = await response.json() as Project;
      setProjectName(""); setProjectSlug("");
      await loadProjects(created.id);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Could not create the project."); }
    finally { setBusy(false); }
  };

  const createEnvironment = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault(); if (!projectId) return;
    setBusy(true); setError("");
    try {
      await request(`/api/workspaces/projects/${projectId}/environments`, "POST", { name: environmentName, tier: environmentTier });
      setEnvironmentName("");
      const response = await fetch(`/api/workspaces/projects/${projectId}/environments`, { cache: "no-store" });
      const result = await response.json() as Environment[];
      setEnvironments(result);
      const created = result.find(x => x.name.toLowerCase() === environmentName.trim().toLowerCase());
      const selected = created ?? result[0];
      setEnvironmentId(selected?.id ?? "");
      onContextChange(selectedProject?.name ?? "Project", selected?.name ?? "No environment");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Could not create the environment."); }
    finally { setBusy(false); }
  };

  const archiveSelected = async (kind: "project" | "environment", confirmed = false) => {
    if (kind === "project" && !projectId || kind === "environment" && !environmentId) return;
    if (!confirmed) { setConfirmArchive(kind); return; }
    setBusy(true); setError("");
    try {
      const path = kind === "project"
        ? `/api/workspaces/projects/${projectId}/archive`
        : `/api/workspaces/projects/${projectId}/environments/${environmentId}/archive`;
      await request(path, "POST");
      if (kind === "project") await loadProjects();
      else {
        const response = await fetch(`/api/workspaces/projects/${projectId}/environments`, { cache: "no-store" });
        const result = await response.json() as Environment[];
        setEnvironments(result); setEnvironmentId(result[0]?.id ?? "");
        onContextChange(selectedProject?.name ?? "Project", result[0]?.name ?? "No environment");
      }
      setConfirmArchive(null);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Could not archive the selected item."); }
    finally { setBusy(false); }
  };

  if (session === "checking") return <>{demoContext}<span className="ep-context-status" role="status">Loading workspace…</span></>;
  if (session === "signed-out") return <>{demoContext}<a className="ep-context-signin" href="/account">Sign in to manage workspace</a></>;
  if (session === "unavailable") return <>{demoContext}<span className="ep-context-status" role="status">Workspace API unavailable</span></>;

  return <>
    <select aria-label="Project" value={projectId} onChange={event => setProjectId(event.target.value)} disabled={!projects.length}>
      {projects.length ? projects.map(project => <option key={project.id} value={project.id}>{project.name}</option>) : <option value="">No projects</option>}
    </select>
    <select aria-label="Environment" value={environmentId} onChange={event => {
      const id = event.target.value; setEnvironmentId(id);
      onContextChange(selectedProject?.name ?? "Project", environments.find(x => x.id === id)?.name ?? "No environment");
    }} disabled={!environments.length}>
      {environments.length ? environments.map(environment => <option key={environment.id} value={environment.id}>{environment.name}</option>) : <option value="">No environments</option>}
    </select>
    <button className="ep-manage-context" onClick={() => { setManaging(true); setError(""); }}>Manage</button>
    {managing && <div className="ep-modal-backdrop" role="presentation" onMouseDown={event => { if (event.target === event.currentTarget) setManaging(false); }}>
      <section className="ep-context-modal" role="dialog" aria-modal="true" aria-labelledby="context-modal-title">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">PERSISTED WORKSPACE</span><h2 id="context-modal-title">Projects & environments</h2></div><button className="ep-icon-button" aria-label="Close workspace manager" onClick={() => setManaging(false)}>×</button></div>
        {error && <p className="ep-context-error" role="alert">{error}</p>}
        {confirmArchive && <div className="ep-context-confirm" role="alertdialog" aria-label="Confirm archive">
          <strong>Archive this {confirmArchive}?</strong>
          <span>{confirmArchive === "project" ? "Its environments will no longer be available in this workspace." : "It will be hidden from the active environment list."}</span>
          <div><button type="button" onClick={() => setConfirmArchive(null)}>Cancel</button><button type="button" disabled={busy} onClick={() => archiveSelected(confirmArchive, true)}>Confirm archive</button></div>
        </div>}
        <div className="ep-context-current">
          <div><span>PROJECT</span><strong>{selectedProject?.name ?? "No project selected"}</strong><small>{selectedProject?.slug ?? "Create a project to continue."}</small></div>
          <button type="button" className="ep-context-archive" disabled={busy || !selectedProject} onClick={() => archiveSelected("project")}>Archive project</button>
        </div>
        <form className="ep-context-form" onSubmit={createProject}>
          <h3>Create a project</h3>
          <label>Project name<input required maxLength={120} value={projectName} onChange={event => setProjectName(event.target.value)} /></label>
          <label>Slug <span>(optional)</span><input maxLength={64} pattern="[a-zA-Z0-9-]+" value={projectSlug} onChange={event => setProjectSlug(event.target.value)} placeholder="derived-from-name" /></label>
          <button className="ep-primary" disabled={busy}>{busy ? "Saving…" : "Create project"}</button>
        </form>
        <div className="ep-context-form">
          <h3>Environment for {selectedProject?.name ?? "selected project"}</h3>
          <div className="ep-context-current"><div><span>ACTIVE ENVIRONMENT</span><strong>{selectedEnvironment?.name ?? "No environment selected"}</strong><small>{selectedEnvironment?.tier ?? "Create an environment to continue."}</small></div><button type="button" className="ep-context-archive" disabled={busy || !selectedEnvironment} onClick={() => archiveSelected("environment")}>Archive environment</button></div>
          <form className="ep-context-inline-form" onSubmit={createEnvironment}>
            <label>Environment name<input required maxLength={80} value={environmentName} onChange={event => setEnvironmentName(event.target.value)} disabled={!selectedProject} /></label>
            <label>Tier<select value={environmentTier} onChange={event => setEnvironmentTier(event.target.value)} disabled={!selectedProject}><option value="development">Development</option><option value="test">Test</option><option value="staging">Staging</option><option value="production">Production</option></select></label>
            <button className="ep-primary" disabled={busy || !selectedProject}>{busy ? "Saving…" : "Create environment"}</button>
          </form>
        </div>
        <p className="ep-context-footnote">These records are stored in your private workspace and access is scoped to your signed-in tenant.</p>
      </section>
    </div>}
  </>;
}
