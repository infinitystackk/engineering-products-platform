"use client";

import { useCallback, useEffect, useState } from "react";

type Cluster = {
  id: string; projectId: string | null; name: string; endpoint: string; status: string;
  kubernetesVersion: string | null; lastConnectedAtUtc: string | null;
};
type Project = { id: string; name: string; slug: string };
type Inventory = {
  version: { gitVersion: string; platform: string };
  namespaces: { name: string; status: string }[];
  nodes: { name: string; ready: boolean; kubeletVersion: string }[];
  pods: { namespace: string; name: string; phase: string }[];
  deployments: { namespace: string; name: string; replicas: number; readyReplicas: number }[];
  capturedAtUtc: string;
};

async function responseError(response: Response) {
  try {
    const body = await response.json();
    return body.detail || body.title || body.error || `Request failed (HTTP ${response.status})`;
  } catch {
    return `Request failed (HTTP ${response.status})`;
  }
}

export default function KubernetesWorkspace() {
  const [clusters, setClusters] = useState<Cluster[]>([]);
  const [projects, setProjects] = useState<Project[]>([]);
  const [projectId, setProjectId] = useState("");
  const [name, setName] = useState("");
  const [endpoint, setEndpoint] = useState("");
  const [bearerToken, setBearerToken] = useState("");
  const [rotationTokens, setRotationTokens] = useState<Record<string, string>>({});
  const [inventory, setInventory] = useState<Inventory | null>(null);
  const [selected, setSelected] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [busy, setBusy] = useState("");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const loadClusters = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const response = await fetch("/api/kubernetes/clusters", { cache: "no-store" });
      if (!response.ok) throw new Error(await responseError(response));
      const rows = await response.json() as Cluster[];
      setClusters(rows);
      if (selected && !rows.some(x => x.id === selected)) setSelected("");
    } catch (e) {
      setError(e instanceof Error ? e.message : "Unable to load Kubernetes clusters.");
    } finally {
      setLoading(false);
    }
  }, [selected]);

  useEffect(() => { void loadClusters(); }, [loadClusters]);
  useEffect(() => {
    let active = true;
    fetch("/api/workspaces/projects", { cache: "no-store" })
      .then(async response => response.ok ? await response.json() as Project[] : [])
      .then(rows => { if (active) setProjects(rows); })
      .catch(() => { if (active) setProjects([]); });
    return () => { active = false; };
  }, []);

  const registerCluster = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true); setError(""); setNotice("");
    try {
      const response = await fetch("/api/kubernetes/clusters", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ name, endpoint, bearerToken, projectId: projectId || null })
      });
      if (!response.ok) throw new Error(await responseError(response));
      setName(""); setEndpoint(""); setBearerToken(""); setProjectId("");
      setNotice("Cluster connection registered. Test connectivity to verify the live API.");
      await loadClusters();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Cluster registration failed.");
    } finally {
      setSaving(false);
    }
  };

  const testConnection = async (cluster: Cluster) => {
    setBusy(cluster.id); setError(""); setNotice("");
    try {
      const response = await fetch(`/api/kubernetes/clusters/${cluster.id}/connection-test`, { method: "POST" });
      if (!response.ok) throw new Error(await responseError(response));
      const result = await response.json();
      setNotice(`Connected to Kubernetes ${result.version.gitVersion} (${result.version.platform}).`);
      await loadClusters();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Cluster connection test failed.");
      await loadClusters();
    } finally {
      setBusy("");
    }
  };

  const loadInventory = async (cluster: Cluster) => {
    setBusy(cluster.id); setError(""); setNotice(""); setInventory(null); setSelected(cluster.id);
    try {
      const response = await fetch(`/api/kubernetes/clusters/${cluster.id}/inventory`, { cache: "no-store" });
      if (!response.ok) throw new Error(await responseError(response));
      setInventory(await response.json() as Inventory);
      setNotice(`Live inventory captured from ${cluster.name}.`);
      await loadClusters();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Unable to read cluster inventory.");
    } finally {
      setBusy("");
    }
  };

  const rotateCredential = async (cluster: Cluster) => {
    const token = rotationTokens[cluster.id] || "";
    if (!token.trim()) { setError("Enter the replacement service-account token first."); return; }
    setBusy(cluster.id); setError(""); setNotice("");
    try {
      const response = await fetch(`/api/kubernetes/clusters/${cluster.id}/credentials`, {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ bearerToken: token })
      });
      if (!response.ok) throw new Error(await responseError(response));
      setRotationTokens(current => ({ ...current, [cluster.id]: "" }));
      setNotice("Credential rotated and encrypted. Test the connection to verify the replacement token.");
      await loadClusters();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Credential rotation failed.");
    } finally {
      setBusy("");
    }
  };

  const disableCluster = async (cluster: Cluster) => {
    if (!window.confirm(`Disable the connection to ${cluster.name}? This does not modify the cluster.`)) return;
    setBusy(cluster.id); setError(""); setNotice("");
    try {
      const response = await fetch(`/api/kubernetes/clusters/${cluster.id}/disable`, { method: "POST" });
      if (!response.ok) throw new Error(await responseError(response));
      setNotice("Cluster connection disabled. No Kubernetes resources were changed.");
      if (selected === cluster.id) { setSelected(""); setInventory(null); }
      await loadClusters();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Unable to disable cluster connection.");
    } finally {
      setBusy("");
    }
  };

  return <div className="ep-content kube-workspace">
    <div className="ep-welcome ep-product-welcome">
      <div>
        <div className="ep-eyebrow"><i/> KUBERNETES MANAGEMENT / LIVE CONNECTIONS</div>
        <div className="ep-title-line"><span className="ep-product-glyph hero-glyph">⎈</span><h1>Kubernetes Management<span className="ep-green">.</span></h1></div>
        <p>Register tenant-owned clusters, verify API access and inspect live read-only inventory.</p>
      </div>
      <div className="ep-actions"><span className="kube-readonly">READ-ONLY OPERATIONS</span></div>
    </div>

    <div className="kube-notice">
      <strong>Safety boundary</strong>
      <span>This milestone only reads cluster version, namespaces, nodes, pods and deployments. It does not apply manifests, change workloads or delete resources. Cluster hosts must be explicitly allowlisted by the platform operator.</span>
    </div>

    {error && <div className="kube-message error" role="alert">{error}</div>}
    {notice && <div className="kube-message success" role="status">{notice}</div>}

    <div className="kube-layout">
      <section className="ep-panel kube-register">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">NEW CONNECTION</span><h2>Register a cluster</h2></div></div>
        <form onSubmit={registerCluster} className="kube-form">
          <label>Cluster name<input required maxLength={120} value={name} onChange={e=>setName(e.target.value)} placeholder="e.g. development-aks"/></label>
          <label>Project (optional)<select value={projectId} onChange={e=>setProjectId(e.target.value)}><option value="">Tenant-level connection</option>{projects.map(project=><option key={project.id} value={project.id}>{project.name}</option>)}</select></label>
          <label>Kubernetes API endpoint<input required type="url" value={endpoint} onChange={e=>setEndpoint(e.target.value)} placeholder="https://api.cluster.example:6443"/></label>
          <label>Service-account bearer token<input required type="password" autoComplete="new-password" value={bearerToken} onChange={e=>setBearerToken(e.target.value)} placeholder="Token is encrypted before persistence"/></label>
          <p className="kube-help">Use a dedicated, least-privilege service account with read-only access to namespaces, nodes, pods, deployments and the version endpoint. The token is encrypted in the platform secret vault and never returned by the API.</p>
          <button className="ep-primary" type="submit" disabled={saving}>{saving?"Registering…":"Register cluster"} <span>↗</span></button>
        </form>
      </section>

      <section className="ep-panel kube-clusters">
        <div className="ep-panel-head"><div><span className="ep-eyebrow">TENANT INVENTORY</span><h2>Cluster connections</h2></div><button className="ep-text-button" onClick={()=>void loadClusters()} disabled={loading}>Refresh ↻</button></div>
        {loading ? <p className="kube-empty">Loading cluster connections…</p> : clusters.length === 0 ? <p className="kube-empty">No clusters registered for this tenant.</p> :
          <div className="kube-cluster-list">{clusters.map(cluster=><article className={selected===cluster.id?"kube-cluster selected":"kube-cluster"} key={cluster.id}>
            <div className="kube-cluster-heading"><strong>{cluster.name}</strong><span className={`kube-status ${cluster.status}`}>{cluster.status}</span></div>
            <code>{cluster.endpoint}</code>
            {cluster.projectId && <small>Project-scoped connection</small>}
            <small>{cluster.kubernetesVersion || "Version not verified"}{cluster.lastConnectedAtUtc? ` · Last connected ${new Date(cluster.lastConnectedAtUtc).toLocaleString()}`:""}</small>
            <label className="kube-rotate">Replace service-account token<input type="password" autoComplete="new-password" value={rotationTokens[cluster.id] || ""} onChange={e=>setRotationTokens(current=>({...current,[cluster.id]:e.target.value}))} placeholder="New token; encrypted before persistence"/></label>
            <div className="kube-actions">
              <button onClick={()=>void rotateCredential(cluster)} disabled={busy===cluster.id||cluster.status==="disabled"}>Rotate credential</button>
              <button onClick={()=>void testConnection(cluster)} disabled={busy===cluster.id||cluster.status==="disabled"}>Test connection</button>
              <button onClick={()=>void loadInventory(cluster)} disabled={busy===cluster.id||cluster.status==="disabled"}>Read inventory</button>
              <button className="danger" onClick={()=>void disableCluster(cluster)} disabled={busy===cluster.id||cluster.status==="disabled"}>Disable</button>
            </div>
          </article>)}</div>}
      </section>
    </div>

    {inventory && <section className="ep-panel kube-inventory">
      <div className="ep-panel-head"><div><span className="ep-eyebrow">LIVE API RESPONSE</span><h2>Cluster inventory</h2></div><span className="kube-version">{inventory.version.gitVersion} · {inventory.version.platform}</span></div>
      <div className="kube-counts">
        <div><strong>{inventory.namespaces.length}</strong><span>Namespaces</span></div>
        <div><strong>{inventory.nodes.length}</strong><span>Nodes</span></div>
        <div><strong>{inventory.pods.length}</strong><span>Pods</span></div>
        <div><strong>{inventory.deployments.length}</strong><span>Deployments</span></div>
      </div>
      <div className="kube-inventory-grid">
        <div><h3>Nodes</h3>{inventory.nodes.map(node=><p key={node.name}><strong>{node.name}</strong><span>{node.ready?"Ready":"NotReady"} · {node.kubeletVersion}</span></p>)}</div>
        <div><h3>Namespaces</h3>{inventory.namespaces.map(row=><p key={row.name}><strong>{row.name}</strong><span>{row.status}</span></p>)}</div>
        <div><h3>Deployments</h3>{inventory.deployments.map(row=><p key={row.namespace+"/"+row.name}><strong>{row.namespace}/{row.name}</strong><span>{row.readyReplicas}/{row.replicas} ready</span></p>)}</div>
        <div><h3>Pods</h3>{inventory.pods.slice(0,100).map(row=><p key={row.namespace+"/"+row.name}><strong>{row.namespace}/{row.name}</strong><span>{row.phase}</span></p>)}</div>
      </div>
      <small className="kube-captured">Captured {new Date(inventory.capturedAtUtc).toLocaleString()} · Results capped at 500 items per resource type.</small>
    </section>}
  </div>;
}
