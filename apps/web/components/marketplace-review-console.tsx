"use client";

import { useCallback, useEffect, useState } from "react";

type Candidate = {
  releaseId: string; slug: string; name: string; description: string; category: string; summary: string;
  version: string; priceMinorUnits: number; currency: string; sha256: string; packageFileName: string;
  status: string; submittedAtUtc: string; archiveValidation: string; malwareScanStatus: string;
  testEvidenceStatus: string; metadata: Record<string, unknown>;
};
type Decision = { id: string; action: string; comment: string; reviewerUserId: string; reviewerName: string; createdAtUtc: string };

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/marketplace/reviews${path}`, { ...init, cache: "no-store", headers: { "content-type": "application/json", ...init?.headers } });
  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    throw new Error(body.error || body.title || (response.status === 403 ? "This account is not authorized to review marketplace releases." : response.status === 401 ? "Sign in to inspect the review queue." : `Request failed (${response.status}).`));
  }
  return response.json() as Promise<T>;
}

export default function MarketplaceReviewConsole() {
  const [items, setItems] = useState<Candidate[]>([]);
  const [selected, setSelected] = useState<Candidate | null>(null);
  const [history, setHistory] = useState<Decision[]>([]);
  const [comment, setComment] = useState("");
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  const load = useCallback(async () => {
    setError("");
    try {
      const queue = await request<Candidate[]>("");
      setItems(queue);
      if (selected && !queue.some(item => item.releaseId === selected.releaseId)) setSelected(null);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Review queue could not be loaded."); }
  }, [selected]);

  useEffect(() => { void load(); }, [load]);
  useEffect(() => {
    if (!selected) { setHistory([]); return; }
    void request<Decision[]>(`/${selected.releaseId}/history`).then(setHistory).catch(reason => setError(reason instanceof Error ? reason.message : "Review history could not be loaded."));
  }, [selected]);

  async function decide(action: "approve" | "reject" | "request-changes") {
    if (!selected) return;
    setBusy(true); setError(""); setMessage("");
    try {
      await request(`/${selected.releaseId}/${action}`, { method: "POST", body: JSON.stringify({ comment }) });
      setMessage(action === "approve" ? "Release approved. Publication still requires a separate publisher." : action === "reject" ? "Release rejected with reviewer feedback." : "Changes requested with reviewer feedback.");
      setComment(""); setSelected(null); await load();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Decision could not be saved."); }
    finally { setBusy(false); }
  }

  return <main className="review-page">
    <header className="site-header"><a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a><nav aria-label="Main navigation"><a href="/catalogue">Catalogue</a><a href="/console">Engineering console</a><a href="/account">Account</a></nav></header>
    <section className="review-shell">
      <div className="review-heading"><div><span className="review-kicker">MARKETPLACE OPERATIONS</span><h1>Release review</h1><p>Inspect each submission’s package identity and available validation evidence before recording a decision.</p></div><button type="button" className="review-refresh" onClick={() => void load()}>Refresh queue</button></div>
      {message && <p className="review-notice" role="status">{message}</p>}{error && <p className="review-error" role="alert">{error}</p>}
      <div className="review-layout"><section className="review-queue" aria-label="Pending release candidates"><div className="review-section-title"><h2>Pending candidates</h2><span>{items.length} queued</span></div>{items.length ? items.map(item => <button type="button" key={item.releaseId} className={`review-item${selected?.releaseId === item.releaseId ? " is-selected" : ""}`} onClick={() => { setSelected(item); setError(""); }}><span className="review-item-top"><strong>{item.name}</strong><small>v{item.version}</small></span><span className="review-item-meta">{item.slug} · {item.category}</span><span className="review-item-state"><i aria-hidden="true"/> {item.status}</span></button>) : <p className="review-empty">{error ? "Queue unavailable until reviewer access and API connectivity are verified." : "No releases are waiting for review."}</p>}</section>
        <section className="review-detail" aria-label="Selected candidate details">{selected ? <><div className="review-detail-top"><div><span className="review-kicker">{selected.category} · {selected.slug}</span><h2>{selected.name}</h2></div><span className="review-version">v{selected.version}</span></div><p>{selected.description}</p><p className="review-summary">{selected.summary}</p><dl className="review-facts"><div><dt>Package</dt><dd>{selected.packageFileName || "Filename unavailable"}</dd></div><div><dt>SHA-256</dt><dd><code>{selected.sha256}</code></dd></div><div><dt>Archive validation</dt><dd>{selected.archiveValidation}</dd></div><div><dt>Malware scan</dt><dd>{selected.malwareScanStatus === "passed" || selected.malwareScanStatus === "clean" ? "Passed" : "Not scanned"}</dd></div><div><dt>Test evidence</dt><dd>{selected.testEvidenceStatus}</dd></div><div><dt>Price draft</dt><dd>{(selected.priceMinorUnits / 100).toFixed(2)} {selected.currency}</dd></div></dl><details className="review-metadata"><summary>Inspect submitted metadata</summary><pre>{JSON.stringify(selected.metadata, null, 2)}</pre></details><section className="review-history"><h3>Decision history</h3>{history.length ? history.map(decision => <article key={decision.id}><strong>{decision.action} · {decision.reviewerName}</strong><time>{new Date(decision.createdAtUtc).toLocaleString()}</time><p>{decision.comment || "No note recorded."}</p></article>) : <p>No decisions recorded for this release.</p>}</section><label className="review-comment">Review note<textarea value={comment} onChange={event => setComment(event.target.value)} maxLength={2000} placeholder="Required for rejection or change requests; optional for approval."/></label><p className="review-policy">Approval requires passing archive validation, a configured malware scan, and passing test evidence. Approval does not publish the release.</p><div className="review-actions"><button disabled={busy} onClick={() => void decide("approve")}>Approve</button><button disabled={busy || comment.trim().length < 5} onClick={() => void decide("request-changes")}>Request changes</button><button disabled={busy || comment.trim().length < 5} onClick={() => void decide("reject")}>Reject</button></div></> : <div className="review-placeholder"><span aria-hidden="true">◎</span><h2>Select a release</h2><p>Review its metadata and recorded evidence before taking an action.</p></div>}</section></div>
      <p className="review-footer">Access is controlled by the API reviewer allowlist. Publication uses a separate publisher allowlist.</p>
    </section>
  </main>;
}
