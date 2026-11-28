"use client";

import { FormEvent, useCallback, useEffect, useState } from "react";

type Decision = { action: string; comment: string; reviewerName: string; createdAtUtc: string };
type Release = { releaseId: string; version: string; status: string; sha256: string; packageFileName: string; createdAtUtc: string; decisions: Decision[] };
type Product = { productId: string; slug: string; name: string; description: string; category: string; summary: string; priceMinorUnits: number; currency: string; status: string; releases: Release[] };
type Fields = { slug: string; name: string; description: string; category: string; summary: string; price: string; currency: string };
const empty: Fields = { slug: "", name: "", description: "", category: "devops", summary: "", price: "5.00", currency: "USD" };

async function api<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/marketplace/owner/products${path}`, { ...init, cache: "no-store" });
  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    throw new Error(body.error || body.title || body.detail || (response.status === 401 ? "Sign in to manage products." : response.status === 403 ? "Only a workspace administrator can manage products." : `Request failed (${response.status}).`));
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>;
}

export default function MarketplaceOwnerConsole() {
  const [products, setProducts] = useState<Product[]>([]);
  const [selected, setSelected] = useState<Product | null>(null);
  const [fields, setFields] = useState<Fields>(empty);
  const [version, setVersion] = useState("1.0.0");
  const [packageFile, setPackageFile] = useState<File | null>(null);
  const [creating, setCreating] = useState(false);
  const [busy, setBusy] = useState(false);
  const [ready, setReady] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const refresh = useCallback(async () => {
    setError("");
    try {
      const result = await api<Product[]>("");
      setProducts(result);
      setSelected(current => current ? result.find(product => product.productId === current.productId) ?? null : null);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Products could not be loaded."); }
    finally { setReady(true); }
  }, []);
  useEffect(() => { void refresh(); }, [refresh]);

  function select(product: Product | null) {
    setSelected(product); setCreating(!product); setError(""); setNotice("");
    setFields(product ? { slug: product.slug, name: product.name, description: product.description, category: product.category,
      summary: product.summary, price: (product.priceMinorUnits / 100).toFixed(2), currency: product.currency } : empty);
  }

  function requestBody(): Fields & { priceMinorUnits: number } {
    return { ...fields, slug: fields.slug.trim(), name: fields.name.trim(), description: fields.description.trim(),
      category: fields.category.trim().toLowerCase(), summary: fields.summary.trim(), currency: fields.currency.trim().toUpperCase(),
      priceMinorUnits: Math.round(Number(fields.price) * 100) };
  }

  async function save(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError(""); setNotice("");
    try {
      if (creating) {
        const created = await api<Product>("", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(requestBody()) });
        setNotice("Private product draft created."); setCreating(false); await refresh(); setSelected(created);
      } else if (selected) {
        const updated = await api<Product>(`/${selected.productId}`, { method: "PUT", headers: { "content-type": "application/json" }, body: JSON.stringify(requestBody()) });
        setNotice("Draft metadata and pricing saved."); setSelected(updated); await refresh();
      }
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Draft could not be saved."); }
    finally { setBusy(false); }
  }

  async function upload(event: FormEvent) {
    event.preventDefault();
    if (!selected || !packageFile) return;
    setBusy(true); setError(""); setNotice("");
    try {
      if (packageFile.size > 100 * 1024 * 1024) throw new Error("Choose a ZIP smaller than 100 MiB.");
      const bytes = await packageFile.arrayBuffer();
      const digest = await crypto.subtle.digest("SHA-256", bytes);
      const sha256 = Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, "0")).join("");
      const manifest = { schemaVersion: "1.0", productSlug: selected.slug, version: version.trim(), title: selected.name,
        description: selected.description, category: selected.category, packageFormat: "zip", artifactFileName: packageFile.name, sha256 };
      const form = new FormData();
      form.set("manifestJson", JSON.stringify(manifest));
      form.set("package", packageFile, packageFile.name);
      const csrf = await api<{ requestToken: string }>("/csrf-token");
      await api(`/${selected.productId}/releases`, { method: "POST", headers: { "X-CSRF-TOKEN": csrf.requestToken }, body: form });
      setPackageFile(null);
      const input = document.getElementById("owner-package-file") as HTMLInputElement | null;
      if (input) input.value = "";
      setNotice(`Version ${version.trim()} uploaded and archive-validated. Malware scan is not configured.`);
      await refresh();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Package upload failed."); }
    finally { setBusy(false); }
  }

  async function submitRelease(release: Release) {
    if (!selected) return;
    setBusy(true); setError(""); setNotice("");
    try {
      await api(`/${selected.productId}/releases/${release.releaseId}/submit`, { method: "POST" });
      setNotice(`Version ${release.version} submitted to private review. It is not published.`);
      await refresh();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Release could not be submitted."); }
    finally { setBusy(false); }
  }

  return <main className="review-page">
    <header className="site-header"><a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a><nav aria-label="Main navigation"><a href="/catalogue">Catalogue</a><a href="/console">Engineering console</a><a href="/console/marketplace/reviews">Release review</a><a href="/account">Account</a></nav></header>
    <section className="review-shell"><div className="review-heading"><div><span className="review-kicker">MARKETPLACE OPERATIONS</span><h1>Product workspace</h1><p>Create a private draft, validate and upload a versioned ZIP, then submit it for independent review. Uploads are size bounded and inspected without running package code.</p></div><button className="review-refresh" type="button" onClick={() => void refresh()}>Refresh</button></div>
      {notice && <p className="review-notice" role="status">{notice}</p>}{error && <p className="review-error" role="alert">{error}</p>}
      <div className="review-layout"><section className="review-queue" aria-label="Owned products"><div className="review-section-title"><h2>Your workspace drafts</h2><button type="button" className="owner-new" onClick={() => select(null)}>New product</button></div>{products.map(product => <button key={product.productId} type="button" className={`review-item${selected?.productId === product.productId ? " is-selected" : ""}`} onClick={() => select(product)}><span className="review-item-top"><strong>{product.name}</strong><small>{product.releases.length} versions</small></span><span className="review-item-meta">{product.slug} · {product.category}</span><span className="review-item-state"><i/> {product.status}</span></button>)}{ready && products.length === 0 && !error && <p className="review-empty">No tenant-owned products yet. Create a private draft to begin.</p>}</section>
        <section className="review-detail" aria-label="Product draft editor"><form className="owner-form" onSubmit={save}><div className="review-section-title"><h2>{creating ? "Create product draft" : selected ? "Draft metadata" : "Select or create a product"}</h2></div>{(creating || selected) && <><div className="owner-fields"><label>Slug<input required pattern="[a-z0-9]+(?:-[a-z0-9]+)*" maxLength={120} value={fields.slug} disabled={!creating && !!selected?.releases.length} onChange={e => setFields({ ...fields, slug: e.target.value })}/></label><label>Name<input required maxLength={160} value={fields.name} onChange={e => setFields({ ...fields, name: e.target.value })}/></label><label>Category<input required pattern="[a-z0-9]+(?:-[a-z0-9]+)*" maxLength={120} value={fields.category} onChange={e => setFields({ ...fields, category: e.target.value })}/></label><label>Summary<input required maxLength={1000} value={fields.summary} onChange={e => setFields({ ...fields, summary: e.target.value })}/></label><label>Description<textarea required maxLength={4000} value={fields.description} onChange={e => setFields({ ...fields, description: e.target.value })}/></label><div className="owner-price"><label>Price (USD)<input required type="number" min="0" max="10000" step="0.01" value={fields.price} onChange={e => setFields({ ...fields, price: e.target.value })}/></label><label>Currency<input required minLength={3} maxLength={3} value={fields.currency} onChange={e => setFields({ ...fields, currency: e.target.value.toUpperCase() })}/></label></div></div><button className="review-refresh" disabled={busy}>{busy ? "Saving…" : creating ? "Create private draft" : "Save draft metadata"}</button></>}</form>
          {selected && <><section className="owner-upload"><h2>Upload a version</h2><p>ZIP only · maximum 100 MiB · inspected for path traversal, links, entry count and expanded size. Package code is never executed. Security scan is not configured.</p><form onSubmit={upload}><label>Semantic version<input required pattern="[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?(?:\+[A-Za-z0-9.-]+)?" value={version} onChange={e => setVersion(e.target.value)}/></label><label>Product ZIP<input id="owner-package-file" required type="file" accept=".zip,application/zip" onChange={e => setPackageFile(e.target.files?.[0] ?? null)}/></label><button className="review-refresh" disabled={busy || !packageFile}>{busy ? "Processing…" : "Validate and upload"}</button></form></section><section className="owner-releases"><h2>Versions and reviewer feedback</h2>{selected.releases.length ? selected.releases.map(release => <article key={release.releaseId} className="owner-release"><div className="review-item-top"><strong>v{release.version}</strong><span className="review-item-state"><i/> {release.status}</span></div><small>{release.packageFileName} · SHA-256 <code>{release.sha256}</code></small><p>Malware scan: not configured · Test evidence: not recorded</p>{release.decisions.map((decision, index) => <blockquote key={`${decision.createdAtUtc}-${index}`}><strong>{decision.action} by {decision.reviewerName}</strong><br/>{decision.comment}</blockquote>)}{["draft", "changes-requested"].includes(release.status) && <button type="button" className="review-submit" disabled={busy} onClick={() => void submitRelease(release)}>Submit for review</button>}</article>) : <p className="review-empty">No releases uploaded yet.</p>}</section></>}
        </section></div><p className="review-footer">Workspace administrators can manage products owned by their tenant. Submissions stay private until independent review and separately authorized publication.</p>
    </section></main>;
}
