"use client";

import { useEffect, useMemo, useState } from "react";

type ProviderId = "azure" | "aws" | "gcp";
type ModuleCapability = {
  id: string;
  name: string;
  category: string;
  maturity: "implemented-validation-only" | "planned";
  validationStatus?: "pending-ci" | "passed" | "failed";
  terraformModulePath?: string | null;
};
type ProviderCapability = {
  id: ProviderId;
  name: string;
  backend: string;
  supportedRegions: string[];
  modules: ModuleCapability[];
};
type ServiceCatalogue = {
  providers: ProviderCapability[];
  implementation?: {
    repository: string;
    revision: string;
    sourcePath: string;
    status: string;
    validation: string;
    moduleCounts: { azure: number; aws: number; gcp: number; total: number };
    environments: string[];
    terraformVersion: string;
    deployment: string;
  };
};
type InfrastructureWorkspace = {
  id: string;
  name: string;
  provider: ProviderId;
  environment: string;
  region: string;
  packageSha256: string;
  status: string;
  configuration: {
    projectName: string;
    networkCidr: string;
    subnetCidr: string;
    approvalRequired: boolean;
  };
};
type InfrastructureValidationJob = {
  id: string;
  workspaceId: string;
  operation: string;
  status: "pending" | "running" | "succeeded" | "failed";
  attempts: number;
  resultJson: string | null;
  error: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
};
type GeneratedPackage = {
  configurationId: string;
  provider: ProviderId;
  environment: string;
  moduleId: string;
  packageSha256: string;
  packageBytes: number;
  files: Record<string, string>;
  packageBase64: string;
  terraformValidation: string;
  planStatus: string;
  applyStatus: string;
  applyEnabled: boolean;
};

const fallbackCatalogue: ServiceCatalogue = {
  providers: [
    { id: "azure", name: "Microsoft Azure", backend: "Azure Storage · Entra ID/OIDC", supportedRegions: ["eastus", "eastus2", "centralus", "northeurope", "westeurope"], modules: [] },
    { id: "aws", name: "Amazon Web Services", backend: "S3 · encryption · native lockfile", supportedRegions: ["us-east-1", "us-west-2", "eu-west-1", "ap-southeast-1"], modules: [] },
    { id: "gcp", name: "Google Cloud Platform", backend: "GCS · object versioning · backend locking", supportedRegions: ["us-central1", "us-east1", "europe-west1", "asia-southeast1"], modules: [] },
  ],
};

const providerLabels: Record<ProviderId, string> = { azure: "Azure", aws: "AWS", gcp: "Google Cloud" };

export default function InfrastructureFactory() {
  const [catalogue, setCatalogue] = useState(fallbackCatalogue);
  const [catalogueConnected, setCatalogueConnected] = useState(false);
  const [provider, setProvider] = useState<ProviderId>("azure");
  const [environment, setEnvironment] = useState("dev");
  const [projectName, setProjectName] = useState("platform-network");
  const [region, setRegion] = useState("eastus");
  const [networkCidr, setNetworkCidr] = useState("10.40.0.0/16");
  const [subnetCidr, setSubnetCidr] = useState("10.40.1.0/24");
  const [approvalRequired, setApprovalRequired] = useState(false);
  const [packageResult, setPackageResult] = useState<GeneratedPackage | null>(null);
  const [selectedFile, setSelectedFile] = useState("main.tf");
  const [errors, setErrors] = useState<string[]>([]);
  const [generating, setGenerating] = useState(false);
  const [workspaceName, setWorkspaceName] = useState("platform-network-dev");
  const [editingWorkspaceId, setEditingWorkspaceId] = useState<string | null>(null);
  const [workspaces, setWorkspaces] = useState<InfrastructureWorkspace[]>([]);
  const [savingWorkspace, setSavingWorkspace] = useState(false);
  const [workspaceError, setWorkspaceError] = useState("");
  const [validationJob, setValidationJob] = useState<InfrastructureValidationJob | null>(null);
  const [selectedModuleIds, setSelectedModuleIds] = useState<string[]>([]);
  const [moduleExport, setModuleExport] = useState<{
    configurationId: string;
    moduleIds: string[];
    packageSha256: string;
    packageBytes: number;
    files: Record<string, string>;
    packageBase64: string;
    terraformValidation: string;
    applyStatus: string;
    applyEnabled: boolean;
  } | null>(null);
  const [exportingModules, setExportingModules] = useState(false);
  const [moduleExportError, setModuleExportError] = useState("");
  const [moduleExportRequiresLogin, setModuleExportRequiresLogin] = useState(false);
  const selectedProvider = catalogue.providers.find((item) => item.id === provider) ?? fallbackCatalogue.providers[0];
  const fileNames = useMemo(() => packageResult ? Object.keys(packageResult.files).sort() : [], [packageResult]);

  useEffect(() => {
    let active = true;
    fetch("/api/iac/catalogue", { cache: "no-store" })
      .then(async (response) => {
        if (!response.ok) throw new Error("Infrastructure service catalogue is unavailable.");
        return await response.json() as ServiceCatalogue;
      })
      .then((data) => {
        if (!active || !Array.isArray(data.providers)) return;
        setCatalogue(data);
        setCatalogueConnected(true);
        const next = data.providers.find((item) => item.id === provider);
        if (next?.supportedRegions?.length) setRegion(next.supportedRegions[0]);
        setSelectedModuleIds(next?.modules?.slice(0, 3).map((module) => module.id) ?? []);
      })
      .catch(() => { if (active) setCatalogueConnected(false); });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    let active = true;
    fetch("/api/iac/workspaces", { cache: "no-store" })
      .then(async (response) => {
        if (response.status === 401 || response.status === 403) throw new Error("Sign in with a tenant administrator account to manage saved workspaces.");
        if (!response.ok) throw new Error("Saved infrastructure workspaces are unavailable.");
        return await response.json() as InfrastructureWorkspace[];
      })
      .then((data) => { if (active && Array.isArray(data)) setWorkspaces(data); })
      .catch((error) => { if (active) setWorkspaceError(error instanceof Error ? error.message : "Saved workspaces are unavailable."); });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    if (!validationJob || (validationJob.status !== "pending" && validationJob.status !== "running")) return;
    let active = true;
    const timer = window.setTimeout(async () => {
      try {
        const response = await fetch(`/api/iac/workspaces/${validationJob.workspaceId}/jobs/${validationJob.id}`, { cache: "no-store" });
        if (!response.ok) throw new Error("Validation job status could not be refreshed.");
        const next = await response.json() as InfrastructureValidationJob;
        if (active) setValidationJob(next);
      } catch (error) {
        if (active) setWorkspaceError(error instanceof Error ? error.message : "Validation job status is unavailable.");
      }
    }, 1500);
    return () => { active = false; window.clearTimeout(timer); };
  }, [validationJob]);

  const refreshWorkspaces = async () => {
    const response = await fetch("/api/iac/workspaces", { cache: "no-store" });
    if (!response.ok) throw new Error(response.status === 401 || response.status === 403 ? "Sign in with a tenant administrator account to manage saved workspaces." : "Saved infrastructure workspaces could not be refreshed.");
    setWorkspaces(await response.json() as InfrastructureWorkspace[]);
  };

  const saveWorkspace = async () => {
    setSavingWorkspace(true);
    setWorkspaceError("");
    try {
      const response = await fetch(editingWorkspaceId ? `/api/iac/workspaces/${editingWorkspaceId}` : "/api/iac/workspaces", {
        method: editingWorkspaceId ? "PUT" : "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({
          name: workspaceName, provider, environment, projectName, region, networkCidr, subnetCidr,
          approvalRequired: environment === "production" || approvalRequired, projectId: null,
        }),
      });
      const data = await response.json() as InfrastructureWorkspace & { error?: string; errors?: Record<string, string[]> | string[] };
      if (!response.ok) {
        const details = data.errors;
        const message = Array.isArray(details) ? details.join(" ") : details ? Object.values(details).flat().join(" ") : "";
        setWorkspaceError(message || data.error || "Workspace could not be saved.");
        return;
      }
      setEditingWorkspaceId(data.id);
      await refreshWorkspaces();
    } catch (error) {
      setWorkspaceError(error instanceof Error ? error.message : "Infrastructure workspace API is unavailable.");
    } finally {
      setSavingWorkspace(false);
    }
  };

  const validateWorkspace = async (workspace: InfrastructureWorkspace) => {
    setWorkspaceError("");
    try {
      const response = await fetch(`/api/iac/workspaces/${workspace.id}/jobs/validate`, { method: "POST" });
      const data = await response.json() as InfrastructureValidationJob & { error?: string; jobId?: string };
      if (!response.ok) {
        setWorkspaceError(data.error || "Terraform validation could not be queued.");
        return;
      }
      setValidationJob(data);
    } catch (error) {
      setWorkspaceError(error instanceof Error ? error.message : "Infrastructure validation worker is unavailable.");
    }
  };

  const loadWorkspace = (workspace: InfrastructureWorkspace) => {
    setProvider(workspace.provider);
    setEnvironment(workspace.environment);
    setProjectName(workspace.configuration.projectName);
    setRegion(workspace.region);
    setNetworkCidr(workspace.configuration.networkCidr);
    setSubnetCidr(workspace.configuration.subnetCidr);
    setApprovalRequired(workspace.configuration.approvalRequired);
    setWorkspaceName(workspace.name);
    setEditingWorkspaceId(workspace.id);
    setPackageResult(null);
    setErrors([]);
  };

  const archiveWorkspace = async (id: string) => {
    setWorkspaceError("");
    try {
      const response = await fetch(`/api/iac/workspaces/${id}/archive`, { method: "POST" });
      if (!response.ok) throw new Error("Workspace could not be archived.");
      if (editingWorkspaceId === id) setEditingWorkspaceId(null);
      await refreshWorkspaces();
    } catch (error) {
      setWorkspaceError(error instanceof Error ? error.message : "Workspace could not be archived.");
    }
  };

  const chooseProvider = (next: ProviderId) => {
    setProvider(next);
    setSelectedModuleIds([]);
    setModuleExport(null);
    setModuleExportError("");
    setModuleExportRequiresLogin(false);
    const nextProvider = catalogue.providers.find((item) => item.id === next);
    setSelectedModuleIds(nextProvider?.modules?.slice(0, 3).map((module) => module.id) ?? []);
    if (nextProvider?.supportedRegions?.length) setRegion(nextProvider.supportedRegions[0]);
    setPackageResult(null);
    setErrors([]);
  };

  const generate = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setGenerating(true);
    setErrors([]);
    setPackageResult(null);
    try {
      const response = await fetch("/api/iac/configurations/generate", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({
          schemaVersion: "1.0", provider, environment, projectName, region,
          networkCidr, subnetCidr, approvalRequired: environment === "production" || approvalRequired,
        }),
      });
      const data = await response.json() as GeneratedPackage | { errors?: string[] };
      if (!response.ok || !("files" in data)) {
        setErrors("errors" in data && data.errors?.length ? data.errors : ["Configuration generation failed."]);
        return;
      }
      setPackageResult(data);
      setSelectedFile(Object.keys(data.files).sort()[0] ?? "main.tf");
    } catch {
      setErrors(["Infrastructure API is unavailable. No configuration package was generated."]);
    } finally {
      setGenerating(false);
    }
  };

  const download = () => {
    if (!packageResult) return;
    const bytes = Uint8Array.from(atob(packageResult.packageBase64), (character) => character.charCodeAt(0));
    const blobUrl = URL.createObjectURL(new Blob([bytes], { type: "application/zip" }));
    const anchor = document.createElement("a");
    anchor.href = blobUrl;
    anchor.download = `${packageResult.configurationId}.zip`;
    anchor.style.display = "none";
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    window.setTimeout(() => URL.revokeObjectURL(blobUrl), 60_000);
  };

  const exportSelectedModules = async () => {
    if (selectedModuleIds.length === 0 || selectedModuleIds.length > 3) return;
    setExportingModules(true);
    setModuleExportError("");
    setModuleExportRequiresLogin(false);
    setModuleExport(null);
    try {
      const response = await fetch("/api/iac/modules/demo-export", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({
          schemaVersion: "1.0",
          provider,
          environment,
          projectName,
          region,
          selectedModules: selectedModuleIds,
        }),
      });
      const data = await response.json() as typeof moduleExport & { errors?: string[] };
      if (response.status === 401 || response.status === 403) {
        setModuleExportRequiresLogin(true);
        setModuleExportError("Sign in with your customer account before downloading the free demo.");
        return;
      }
      if (!response.ok || !data || !("packageBase64" in data) || !data.packageBase64) {
        setModuleExportError(data?.errors?.join(" ") || "Selected Terraform modules could not be exported.");
        return;
      }
      setModuleExport(data);
    } catch (error) {
      setModuleExportError(error instanceof Error ? error.message : "Infrastructure module export is unavailable.");
    } finally {
      setExportingModules(false);
    }
  };

  const downloadModuleExport = () => {
    if (!moduleExport) return;
    const bytes = Uint8Array.from(atob(moduleExport.packageBase64), (character) => character.charCodeAt(0));
    const blobUrl = URL.createObjectURL(new Blob([bytes], { type: "application/zip" }));
    const anchor = document.createElement("a");
    anchor.href = blobUrl;
    anchor.download = `${moduleExport.configurationId}.zip`;
    anchor.style.display = "none";
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    window.setTimeout(() => URL.revokeObjectURL(blobUrl), 60_000);
  };

  return <div className="ep-content iac-factory">
    <div className="ep-welcome">
      <div>
        <div className="ep-eyebrow"><i/> INFRASTRUCTURE FACTORY / CONFIGURE & GENERATE</div>
        <h1>Infrastructure as Code<span className="ep-green">.</span></h1>
        <p>Export the complete pinned provider source first. The network-baseline wizard is a separate, optional starter package and is not the full Infrastructure product.</p>
      </div>
      <span className="ep-badge warning">Configuration only · no cloud execution</span>
    </div>

    <div className="iac-safety-banner" role="status">
      <strong>Safe generation mode</strong>
      <span>The API validates inputs and creates a downloadable Terraform package. It does not run Terraform, contact a cloud provider, create state storage, or deploy resources.</span>
    </div>

    {catalogue.implementation && <section className="ep-panel" aria-label="Integrated multi-cloud Terraform implementation">
      <div className="ep-panel-head">
        <div><span className="ep-eyebrow">MULTI-CLOUD TERRAFORM SOURCE</span><h2>{catalogue.implementation.moduleCounts.total} reusable module directories</h2></div>
        <span className="ep-badge warning">Integrated · validation pending</span>
      </div>
      <p>Provider root compositions and isolated dev, QA, staging and production examples are linked into this platform. Terraform CLI validation is still pending; no cloud deployment is enabled.</p>
      <p className="ep-helper">Catalogue: Azure {catalogue.implementation.moduleCounts.azure} · AWS {catalogue.implementation.moduleCounts.aws} · Google Cloud {catalogue.implementation.moduleCounts.gcp} modules</p>
      <p><small>Terraform {catalogue.implementation.terraformVersion} · {catalogue.implementation.environments.join(" / ")} · deployment {catalogue.implementation.deployment}</small></p>
      <a href={catalogue.implementation.repository} target="_blank" rel="noreferrer">Open Terraform source repository ↗</a>
    </section>}

    <div className="iac-provider-grid" role="group" aria-label="Cloud provider">
      {catalogue.providers.map((item) => <button key={item.id} type="button" className={`iac-provider-card ${provider === item.id ? "selected" : ""}`} aria-pressed={provider === item.id} onClick={() => chooseProvider(item.id)}>
        <span className="iac-provider-mark">{item.id === "azure" ? "A" : item.id === "aws" ? "a" : "G"}</span>
        <span><strong>{item.name}</strong><small>{item.backend}</small></span>
        <span className="iac-provider-state">Network · validation-only</span>
      </button>)}
    </div>

    <section className="ep-panel iac-capabilities" id="iac-source-export">
      <div className="ep-panel-head"><div><span className="ep-eyebrow">FREE DEMO DOWNLOAD · {catalogueConnected ? "PINNED SOURCE" : "CATALOGUE OFFLINE"}</span><h2>{selectedProvider.name} service modules</h2></div><span className={`ep-badge ${catalogueConnected ? "success" : "warning"}`}>{catalogueConnected ? "Source catalogue connected" : "API offline"}</span></div>
      <p>Choose up to three reusable service modules for a free demo ZIP. The API enforces this limit and excludes the full provider root and paid source bundle.</p>
      <div className="ep-action-row">
        <span className="ep-helper">{selectedModuleIds.length} of 3 free demo modules selected</span>
        <button className="ep-secondary" type="button" onClick={() => setSelectedModuleIds(selectedProvider.modules.slice(0, 3).map((module) => module.id))}>Select 3 demo modules</button>
        <button className="ep-secondary" type="button" onClick={() => setSelectedModuleIds([])}>Clear</button>
        <button className="ep-primary" type="button" onClick={exportSelectedModules} disabled={exportingModules || selectedModuleIds.length === 0 || selectedModuleIds.length > 3}>{exportingModules ? "Preparing demo ZIP…" : "Download free demo"} ↓</button>
      </div>
      {moduleExportError && <div className="iac-errors" role="alert">{moduleExportError}{moduleExportRequiresLogin && <> <a href="/account?returnTo=%2Fconsole%2Fproducts%2Fiac">Sign in or create an account ↗</a></>}</div>}
      <div className="iac-capability-list">{selectedProvider.modules.length ? selectedProvider.modules.map((module) => <article key={module.id}>
        <label className="iac-module-select"><input type="checkbox" checked={selectedModuleIds.includes(module.id)} onChange={(event) => setSelectedModuleIds((current) => event.target.checked ? (current.length < 3 ? [...current, module.id] : current) : current.filter((id) => id !== module.id))}/><span><strong>{module.name}</strong><small>{module.category}{module.terraformModulePath ? ` · ${module.terraformModulePath}` : ""}</small></span></label>
        <span className={`ep-badge ${module.maturity === "implemented-validation-only" ? "success" : "neutral"}`}>{module.maturity === "implemented-validation-only" ? (module.validationStatus === "passed" ? "Validated" : "Source integrated · validation pending") : "Planned"}</span>
      </article>) : <article><span><strong>Module catalogue unavailable</strong><small>Connect the API and load the pinned Terraform source catalogue.</small></span></article>}</div>
      <p className="ep-disclaimer">The free archive contains only the selected module directories and a review scaffold. It does not include the complete provider root, full environment bundle, payment entitlement or deployment capability. Source integration does not mean Terraform validation has passed.</p>
      <div className="ep-panel-head" style={{ marginTop: 24 }}>
        <div><span className="ep-eyebrow">FULL PROVIDER BUNDLE · UNAVAILABLE</span><h3>Complete {selectedProvider.name} provider template</h3><p>All provider modules, original root composition, typed inputs, backend examples and environment configurations.</p></div>
        <span className="ep-badge neutral">Disabled for MVP</span>
      </div>
      <p className="ep-helper">This MVP provides free demo module exports only. Paid bundles and checkout are disabled.</p>
      {moduleExport && <div className="iac-generated-package" aria-live="polite">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">FREE DEMO MODULE EXPORT · {moduleExport.packageBytes.toLocaleString()} BYTES</span><h3>{moduleExport.configurationId}</h3></div><button className="ep-primary" type="button" onClick={downloadModuleExport}>Download ZIP ↓</button></div>
        <p>{moduleExport.moduleIds.length} source modules · SHA-256 <code>{moduleExport.packageSha256}</code></p>
        <p>Archive root: terraform-iac/ · Terraform validation: not run · apply: disabled</p>
        <div className="iac-file-list">{Object.keys(moduleExport.files).sort().map((file) => <small key={file}>{file}</small>)}</div>
      </div>}
    </section>

    <div className="iac-workbench-grid">
      <form className="ep-panel iac-form" onSubmit={generate}>
        <div className="ep-panel-head"><div><span className="ep-eyebrow">CONFIGURATION WIZARD</span><h2>Network baseline starter</h2></div><span className="ep-badge warning">Starter package · not full provider source</span></div>
        <div className="iac-field-grid">
          <label>Workspace name<input value={workspaceName} onChange={(event) => setWorkspaceName(event.target.value)} required maxLength={120}/></label>
          <label>Environment<select value={environment} onChange={(event) => { setEnvironment(event.target.value); if (event.target.value === "production") setApprovalRequired(true); }}>
            <option value="dev">Development</option><option value="test">Test / QA</option><option value="staging">Staging / UAT</option><option value="production">Production</option>
          </select></label>
          <label>Project slug<input value={projectName} onChange={(event) => setProjectName(event.target.value)} required minLength={3} maxLength={40} pattern="[a-z][a-z0-9-]*[a-z0-9]" aria-describedby="iac-project-help"/><small id="iac-project-help">Lowercase letters, numbers and hyphens.</small></label>
          <label>Region<select value={region} onChange={(event) => setRegion(event.target.value)}>{selectedProvider.supportedRegions.map((value) => <option value={value} key={value}>{value}</option>)}</select></label>
          <label>Network CIDR<input value={networkCidr} onChange={(event) => setNetworkCidr(event.target.value)} required aria-label="Network CIDR"/></label>
          <label>Private subnet CIDR<input value={subnetCidr} onChange={(event) => setSubnetCidr(event.target.value)} required aria-label="Private subnet CIDR"/></label>
        </div>
        <div className="iac-state-summary"><span className="ep-eyebrow">REMOTE STATE CONFIGURATION</span><strong>{selectedProvider.backend}</strong><code>{projectName || "project"}/{environment}/network.tfstate</code><small>Example config only. Backend storage, identity, encryption and access policies must be provisioned separately.</small></div>
        <label className="iac-approval"><input type="checkbox" checked={environment === "production" || approvalRequired} disabled={environment === "production"} onChange={(event) => setApprovalRequired(event.target.checked)}/><span><strong>Require human approval for production</strong><small>This records the requested gate in the generated package. Approval execution is not implemented.</small></span></label>
        <div className="ep-action-row">
          <button className="ep-primary" type="submit" disabled={generating} aria-busy={generating}>{generating ? "Generating starter…" : "Generate network starter"}<span>↗</span></button>
          <button className="ep-secondary" type="button" onClick={saveWorkspace} disabled={savingWorkspace}>{savingWorkspace ? "Saving…" : editingWorkspaceId ? "Update workspace" : "Save workspace"}</button>
        </div>
        {workspaceError && <div className="iac-errors" role="alert">{workspaceError}</div>}
        {errors.length > 0 && <div className="iac-errors" role="alert"><strong>Configuration was not generated</strong><ul>{errors.map((error) => <li key={error}>{error}</li>)}</ul></div>}
      </form>

      <div className="iac-side-stack">
        <section className="ep-panel iac-architecture">
          <div className="ep-panel-head"><div><span className="ep-eyebrow">CONFIGURATION PREVIEW</span><h2>Network topology</h2></div><span className="ep-badge">Dynamic</span></div>
          <svg viewBox="0 0 520 205" role="img" aria-label={`${providerLabels[provider]} ${networkCidr} network containing private subnet ${subnetCidr}`}>
            <rect x="18" y="22" width="484" height="160" rx="13" className="iac-svg-boundary"/>
            <text x="36" y="47" className="iac-svg-label">{providerLabels[provider]} · {region} · {environment}</text>
            <rect x="45" y="72" width="430" height="76" rx="9" className="iac-svg-network"/>
            <text x="60" y="96" className="iac-svg-title">Private network · {networkCidr || "CIDR pending"}</text>
            <rect x="60" y="108" width="270" height="25" rx="5" className="iac-svg-subnet"/>
            <text x="72" y="125" className="iac-svg-title">Private subnet · {subnetCidr || "CIDR pending"}</text>
            <text x="346" y="124" className="iac-svg-muted">No public IP path</text>
          </svg>
          <p className="ep-helper">Diagram reflects the selected provider, region, environment and CIDRs. No resource exists until a separately reviewed apply.</p>
        </section>

        <section className="ep-panel iac-lifecycle">
          <div className="ep-panel-head"><div><span className="ep-eyebrow">EXECUTION LIFECYCLE</span><h2>Current state</h2></div><span className="ep-badge warning">Not deployed</span></div>
          <div><span>Configuration input</span><strong>{packageResult ? "Generated" : "Draft"}</strong></div>
          <div><span>Terraform CLI validation</span><strong>{packageResult?.terraformValidation ?? "Not run"}</strong></div>
          <div><span>Terraform plan / approval</span><strong>{packageResult?.planStatus ?? "Not run"}</strong></div>
          <div><span>Apply / inventory / drift</span><strong>Unavailable</strong></div>
          <small>Cost estimate unavailable · no price source configured.</small>
        </section>
      </div>
    </div>

    <section className="ep-panel iac-saved-workspaces">
      <div className="ep-panel-head"><div><span className="ep-eyebrow">PERSISTED TENANT WORKSPACES</span><h2>Saved infrastructure configurations</h2></div><span className="ep-badge">{workspaces.length} active</span></div>
      {workspaces.length ? <div className="iac-capability-list">{workspaces.map((workspace) => <article key={workspace.id}>
        <span><strong>{workspace.name}</strong><small>{providerLabels[workspace.provider]} · {workspace.environment} · {workspace.region} · SHA-256 {workspace.packageSha256.slice(0, 12)}…</small></span>
        <span className="ep-action-row"><button className="ep-secondary" type="button" onClick={() => loadWorkspace(workspace)}>Load</button><button className="ep-secondary" type="button" onClick={() => validateWorkspace(workspace)} disabled={validationJob?.workspaceId === workspace.id && (validationJob.status === "pending" || validationJob.status === "running")}>Validate</button><button className="ep-secondary" type="button" onClick={() => archiveWorkspace(workspace.id)}>Archive</button></span>
      </article>)}</div> : <p className="ep-helper">No saved workspaces are available for this tenant. Save the current validated configuration to create one.</p>}
      {validationJob && <div className="iac-validation-result" role="status" aria-live="polite">
        <strong>Terraform validation · {validationJob.status}</strong>
        <small>Job {validationJob.id} · attempt {validationJob.attempts}</small>
        {validationJob.error && <p role="alert">{validationJob.error}</p>}
        {validationJob.resultJson && <pre>{validationJob.resultJson}</pre>}
      </div>}
      <p className="ep-disclaimer">Validation runs in a separate non-privileged worker container with no cloud credentials. It executes terraform fmt, init with backend disabled, and validate only. Plan, apply, destroy and cloud API access are not enabled.</p>
    </section>



    {packageResult && <section className="ep-panel iac-generated-package" aria-live="polite">
      <div className="ep-panel-head"><div><span className="ep-eyebrow">GENERATED PACKAGE · {packageResult.packageBytes.toLocaleString()} BYTES</span><h2>{packageResult.configurationId}</h2></div><button className="ep-primary" type="button" onClick={download}>Download ZIP <span>↓</span></button></div>
      <div className="iac-package-meta"><span>SHA-256 <code>{packageResult.packageSha256}</code></span><span>Terraform CLI validation <strong>Not run</strong></span><span>Apply <strong>Disabled</strong></span></div>
      <div className="iac-code-layout"><nav className="iac-file-list" aria-label="Generated Terraform files">{fileNames.map((file) => <button type="button" key={file} className={selectedFile === file ? "active" : ""} onClick={() => setSelectedFile(file)}>{file}</button>)}</nav><pre className="iac-code-view"><code>{packageResult.files[selectedFile] ?? "Choose a file to inspect."}</code></pre></div>
    </section>}
  </div>;
}
