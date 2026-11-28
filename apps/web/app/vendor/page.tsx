"use client";
import { ChangeEvent, FormEvent, useEffect, useState } from "react";

type VendorProfile = { id: string; slug: string; businessName: string; website: string | null; description: string; isPublic: boolean };
type Listing = {
  productId: string; listingId: string; slug: string; name: string; description: string; category: string; summary: string;
  listingType: string; submissionStatus: string; isPublished: boolean; tags: string[]; screenshots: string[];
  documentationUrls: string[]; supportedPlatforms: string[]; dependencies: string[]; pricingModel: string;
  priceAmount: number | null; currency: string; licenseName: string; licenseTermsUrl: string | null;
  releaseNotes: string; prerequisites: string[]; compatibility: string[]; evidenceUrls: string[]; requiredPermissions: string[]; thirdPartyDependencies: string[]; deliverables: string[]; exclusions: string[]; supportPolicy: string; testScope: string; requiredCosts: string; rollbackSteps: string; riskClassification: string; sellerRightsConfirmed: boolean; contentSafetyConfirmed: boolean; productLifecycleStatus: string; latestPublishedVersion: string | null; updatedAtUtc: string;
};
type ListingForm = {
  slug: string; name: string; description: string; category: string; summary: string; tags: string;
  screenshots: string; documentationUrls: string; supportedPlatforms: string; dependencies: string;
  prerequisites: string; compatibility: string; evidenceUrls: string; requiredPermissions: string; thirdPartyDependencies: string; deliverables: string; exclusions: string; supportPolicy: string; testScope: string; requiredCosts: string; rollbackSteps: string; riskClassification: string; sellerRightsConfirmed: boolean; contentSafetyConfirmed: boolean;
  pricingModel: string; priceAmount: string; currency: string; licenseName: string; licenseTermsUrl: string; releaseNotes: string;
};
const emptyForm: ListingForm = { slug: "", name: "", description: "", category: "automation", summary: "", tags: "", screenshots: "", documentationUrls: "", supportedPlatforms: "", dependencies: "", prerequisites: "", compatibility: "", evidenceUrls: "", requiredPermissions: "", thirdPartyDependencies: "", deliverables: "", exclusions: "", supportPolicy: "", testScope: "", requiredCosts: "", rollbackSteps: "", riskClassification: "", sellerRightsConfirmed: false, contentSafetyConfirmed: false, pricingModel: "free", priceAmount: "", currency: "USD", licenseName: "Commercial", licenseTermsUrl: "", releaseNotes: "" };
async function request<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, { ...init, cache: "no-store", headers: { ...(init?.headers || {}), ...(init?.body && !(init.body instanceof FormData) ? { "content-type": "application/json" } : {}) } });
  if (!response.ok) { const body = await response.json().catch(() => ({})); throw new Error(body.title || body.error || ("Request failed (" + response.status + ")")); }
  return response.status === 204 ? undefined as T : response.json();
}
const split = (value: string) => value.split(",").map(x => x.trim()).filter(Boolean);
const join = (value: string[]) => value.join(", ");

export default function VendorWorkspacePage() {
  const [profile, setProfile] = useState<VendorProfile | null>(null);
  const [listings, setListings] = useState<Listing[]>([]);
  const [form, setForm] = useState<ListingForm>(emptyForm);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [businessName, setBusinessName] = useState("");
  const [website, setWebsite] = useState("");
  const [description, setDescription] = useState("");
  const [selectedProduct, setSelectedProduct] = useState<Listing | null>(null);
  const [version, setVersion] = useState("");
  const [packageFile, setPackageFile] = useState<File | null>(null);
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  async function load() {
    const [vendor, rows] = await Promise.all([
      request<VendorProfile>("/api/vendor/profile"),
      request<Listing[]>("/api/vendor/listings")
    ]);
    setProfile(vendor); setBusinessName(vendor.businessName); setWebsite(vendor.website || ""); setDescription(vendor.description); setListings(rows);
  }
  useEffect(() => { load().catch(e => setError(e.message)).finally(() => setLoading(false)); }, []);

  function update<K extends keyof ListingForm>(key: K, value: ListingForm[K]) { setForm(current => ({ ...current, [key]: value })); }
  function editListing(row: Listing) {
    setEditingId(row.productId);
    setForm({
      slug: row.slug, name: row.name, description: row.description, category: row.category, summary: row.summary,
      tags: join(row.tags), screenshots: join(row.screenshots), documentationUrls: join(row.documentationUrls),
      supportedPlatforms: join(row.supportedPlatforms), dependencies: join(row.dependencies), prerequisites: join(row.prerequisites), compatibility: join(row.compatibility), evidenceUrls: join(row.evidenceUrls), requiredPermissions: join(row.requiredPermissions), thirdPartyDependencies: join(row.thirdPartyDependencies), deliverables: join(row.deliverables), exclusions: join(row.exclusions), supportPolicy: row.supportPolicy, testScope: row.testScope, requiredCosts: row.requiredCosts, rollbackSteps: row.rollbackSteps, riskClassification: row.riskClassification, sellerRightsConfirmed: row.sellerRightsConfirmed, contentSafetyConfirmed: row.contentSafetyConfirmed, pricingModel: row.pricingModel,
      priceAmount: row.priceAmount === null ? "" : String(row.priceAmount), currency: row.currency, licenseName: row.licenseName,
      licenseTermsUrl: row.licenseTermsUrl || "", releaseNotes: row.releaseNotes
    });
    setSelectedProduct(row);
  }
  function resetForm() { setEditingId(null); setForm(emptyForm); setSelectedProduct(null); }

  async function saveProfile(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError(""); setNotice("");
    try {
      const result = await request<VendorProfile>("/api/vendor/profile", { method: "PUT", body: JSON.stringify({ businessName, website: website || null, description }) });
      setProfile(result); setNotice("Publisher profile saved.");
    } catch (e) { setError(e instanceof Error ? e.message : "Profile update failed."); }
    finally { setBusy(false); }
  }

  async function saveListing(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError(""); setNotice("");
    const payload = {
      ...form, pricingModel: "free", priceAmount: null, currency: "USD", tags: split(form.tags), screenshots: split(form.screenshots), documentationUrls: split(form.documentationUrls),
      supportedPlatforms: split(form.supportedPlatforms), dependencies: split(form.dependencies), prerequisites: split(form.prerequisites), compatibility: split(form.compatibility), evidenceUrls: split(form.evidenceUrls), requiredPermissions: split(form.requiredPermissions), thirdPartyDependencies: split(form.thirdPartyDependencies), deliverables: split(form.deliverables), exclusions: split(form.exclusions),

    };
    try {
      if (editingId) await request("/api/vendor/listings/" + editingId, { method: "PUT", body: JSON.stringify(payload) });
      else await request("/api/vendor/listings", { method: "POST", body: JSON.stringify(payload) });
      await load(); resetForm(); setNotice(editingId ? "Listing changes saved. Submit the updated listing for review." : "Product Registry identity and third-party listing created.");
    } catch (e) { setError(e instanceof Error ? e.message : "Listing save failed."); }
    finally { setBusy(false); }
  }

  async function uploadRelease(event: FormEvent) {
    event.preventDefault();
    if (!selectedProduct || !packageFile) return;
    if (packageFile.size > 100 * 1024 * 1024) { setError("ZIP packages must be 100 MiB or smaller."); return; }
    setBusy(true); setError(""); setNotice("");
    try {
      const digest = await crypto.subtle.digest("SHA-256", await packageFile.arrayBuffer());
      const sha256 = Array.from(new Uint8Array(digest)).map(x => x.toString(16).padStart(2, "0")).join("");
      const manifest = {
        schemaVersion: "1.0", productSlug: selectedProduct.slug, version, title: selectedProduct.name,
        description: selectedProduct.description, category: selectedProduct.category, packageFormat: "zip",
        artifactFileName: packageFile.name, sha256
      };
      const formData = new FormData();
      formData.append("package", packageFile);
      formData.append("manifest", JSON.stringify(manifest));
      const release = await request<{ status: string }>("/api/product-factory/products/" + selectedProduct.productId + "/versions", { method: "POST", body: formData });
      if (release.status !== "validated") throw new Error("Package validation did not pass. The release was quarantined and is not publishable.");
      await request("/api/product-factory/products/" + selectedProduct.productId + "/versions/" + encodeURIComponent(version) + "/publish", { method: "POST" });
      await load();
      setSelectedProduct(current => current ? { ...current, productLifecycleStatus: "published", latestPublishedVersion: version } : current);
      setNotice("Package validated, digest verified and technical release published to the private registry. Submit the listing for moderation when ready.");
      setPackageFile(null); setVersion("");
    } catch (e) { setError(e instanceof Error ? e.message : "Package upload failed."); }
    finally { setBusy(false); }
  }

  async function submitForReview(row: Listing) {
    setBusy(true); setError(""); setNotice("");
    try { await request("/api/vendor/listings/" + row.productId + "/submit", { method: "POST", body: "{}" }); await load(); setNotice("Listing submitted to Product Moderation. It remains private until approval."); }
    catch (e) { setError(e instanceof Error ? e.message : "Submission failed."); }
    finally { setBusy(false); }
  }

  if (loading) return <main className="vendor-page"><p role="status">Loading vendor workspace…</p></main>;
  if (error && !profile) return <main className="vendor-page"><div className="vendor-error" role="alert">{error}</div><a href="/account">Return to account</a></main>;

  return <main className="vendor-page">
    <header className="vendor-header"><a href="/" className="brand"><span className="brand-mark">EX</span><span>Enginexa<span className="brand-muted"> Engineering the next generation.</span></span></a><nav><a href="/account">Account</a><a href="/products">Catalogue</a></nav></header>
    <section className="vendor-hero"><span className="vendor-eyebrow">PUBLISHER CONTROL / {profile?.slug}</span><h1>Build your product presence<span>.</span></h1><p>Create a stable Product Registry identity, upload a validated release through Product Factory, and submit listing metadata for moderator approval. Only approved listings are public.</p><div className="vendor-stats"><div><strong>{listings.length}</strong><span>PRODUCT LISTINGS</span></div><div><strong>{listings.filter(x => x.submissionStatus === "pending").length}</strong><span>IN REVIEW</span></div><div><strong>{listings.filter(x => x.isPublished).length}</strong><span>PUBLIC LISTINGS</span></div></div></section>
    {error && <div className="vendor-error" role="alert">{error}</div>}{notice && <div className="vendor-notice" role="status">{notice}</div>}
    <section className="vendor-panel"><div className="vendor-panel-head"><div><span className="vendor-eyebrow">PUBLIC IDENTITY</span><h2>Publisher profile</h2><p>Your public profile is created after vendor approval. Contact details are not shown here.</p></div><span className="vendor-status-pill">{profile?.isPublic ? "Approved publisher" : "Profile unavailable"}</span></div>
      <form className="vendor-form vendor-profile-form" onSubmit={saveProfile}>
        <label>Business name<input required maxLength={160} value={businessName} onChange={e => setBusinessName(e.target.value)} /></label>
        <label>Website<input type="url" value={website} onChange={e => setWebsite(e.target.value)} placeholder="https://example.com" /></label>
        <label className="wide">Public description<textarea required maxLength={2000} rows={3} value={description} onChange={e => setDescription(e.target.value)} /></label>
        <button className="vendor-button primary" disabled={busy}>Save publisher profile</button>
      </form>
    </section>
    <section className="vendor-panel"><div className="vendor-panel-head"><div><span className="vendor-eyebrow">PRODUCT REGISTRY / CATALOGUE</span><h2>{editingId ? "Edit product listing" : "Create a product listing"}</h2><p>Each listing creates or updates one stable Product Registry identity. A duplicate slug is rejected.</p></div>{editingId && <button className="vendor-button" onClick={resetForm} type="button">Cancel edit</button>}</div>
      <form className="vendor-form" onSubmit={saveListing}>
        <label>Product slug<input required pattern="[a-z0-9]+(-[a-z0-9]+)*" maxLength={120} disabled={!!editingId} value={form.slug} onChange={e => update("slug", e.target.value)} placeholder="secure-release-tool" /></label>
        <label>Product name<input required maxLength={160} value={form.name} onChange={e => update("name", e.target.value)} /></label>
        <label className="wide">Description<textarea required maxLength={4000} rows={3} value={form.description} onChange={e => update("description", e.target.value)} /></label>
        <label>Category<input required maxLength={120} value={form.category} onChange={e => update("category", e.target.value)} /></label>
        <label>Short summary<input required maxLength={1000} value={form.summary} onChange={e => update("summary", e.target.value)} /></label>
        <label>Tags (comma separated)<input value={form.tags} onChange={e => update("tags", e.target.value)} placeholder="terraform, security, automation" /></label>
        <label>Supported platforms<input value={form.supportedPlatforms} onChange={e => update("supportedPlatforms", e.target.value)} placeholder="Azure, AWS, GCP" /></label>
        <label>Dependencies<input value={form.dependencies} onChange={e => update("dependencies", e.target.value)} placeholder=".NET 10, Terraform 1.9+" /></label>
        <label>Prerequisites *<textarea required rows={2} value={form.prerequisites} onChange={e => update("prerequisites", e.target.value)} placeholder="Comma-separated prerequisites" /></label>
        <label>Compatibility *<textarea required rows={2} value={form.compatibility} onChange={e => update("compatibility", e.target.value)} placeholder="Versions, operating systems, cloud platforms" /></label>
        <label>Evidence URLs *<textarea required rows={2} value={form.evidenceUrls} onChange={e => update("evidenceUrls", e.target.value)} placeholder="HTTPS links to test reports or validation evidence" /></label>
        <label>Required permissions *<textarea required rows={2} value={form.requiredPermissions} onChange={e => update("requiredPermissions", e.target.value)} placeholder="Comma-separated permissions; use None if none" /></label>
        <label>Third-party dependencies *<textarea required rows={2} value={form.thirdPartyDependencies} onChange={e => update("thirdPartyDependencies", e.target.value)} placeholder="Dependencies and licences; use None if none" /></label>
        <label>Deliverables *<textarea required rows={2} value={form.deliverables} onChange={e => update("deliverables", e.target.value)} /></label>
        <label>Exclusions *<textarea required rows={2} value={form.exclusions} onChange={e => update("exclusions", e.target.value)} /></label>
        <label>Support policy *<textarea required rows={3} maxLength={2000} value={form.supportPolicy} onChange={e => update("supportPolicy", e.target.value)} placeholder="Support scope and response expectations" /></label>
        <label>Test scope *<textarea required rows={3} maxLength={2000} value={form.testScope} onChange={e => update("testScope", e.target.value)} placeholder="What was tested and what was not tested" /></label>
        <label>Required costs *<textarea required rows={2} maxLength={2000} value={form.requiredCosts} onChange={e => update("requiredCosts", e.target.value)} placeholder="Cloud/service costs, or None" /></label>
        <label>Rollback steps *<textarea required rows={3} maxLength={4000} value={form.rollbackSteps} onChange={e => update("rollbackSteps", e.target.value)} /></label>
        <label>Risk / impact classification *<select required value={form.riskClassification} onChange={e => update("riskClassification", e.target.value)}><option value="">Select risk level</option><option value="read-only">Read-only</option><option value="configuration-changing">Configuration-changing</option><option value="infrastructure-changing">Infrastructure-changing</option><option value="destructive">Destructive potential</option></select></label>
        <p className="wide">Do not claim “production-ready”, “secure” or “zero downtime”. State exactly what was tested and provide evidence; unsupported claims are rejected.</p>
        <label className="wide"><input type="checkbox" required checked={form.sellerRightsConfirmed} onChange={e => update("sellerRightsConfirmed", e.target.checked)} /> I own or am authorised to distribute all submitted materials and licences.</label>
        <label className="wide"><input type="checkbox" required checked={form.contentSafetyConfirmed} onChange={e => update("contentSafetyConfirmed", e.target.checked)} /> I confirm the package contains no secrets, customer data, private keys or unauthorised proprietary assets.</label>
        <label>Screenshots (HTTPS URLs)<textarea rows={2} value={form.screenshots} onChange={e => update("screenshots", e.target.value)} /></label>
        <label>Documentation URLs (HTTPS)<textarea rows={2} value={form.documentationUrls} onChange={e => update("documentationUrls", e.target.value)} /></label>
        <label>Pricing model<select value="free" disabled><option value="free">Free — checkout disabled</option></select></label>
        <label>License<input required maxLength={120} value={form.licenseName} onChange={e => update("licenseName", e.target.value)} /></label>
        <label>License terms URL<input type="url" value={form.licenseTermsUrl} onChange={e => update("licenseTermsUrl", e.target.value)} /></label>
        <label className="wide">Release notes<textarea rows={3} maxLength={4000} value={form.releaseNotes} onChange={e => update("releaseNotes", e.target.value)} /></label>
        <button className="vendor-button primary" disabled={busy}>{busy ? "Saving…" : editingId ? "Save listing changes" : "Create product listing"}</button>
      </form>
    </section>
    <section className="vendor-panel"><div className="vendor-panel-head"><div><span className="vendor-eyebrow">RELEASE PIPELINE</span><h2>Your product listings</h2><p>Upload and publish a technical release before submitting its listing for moderation.</p></div></div>
      {listings.length === 0 ? <div className="vendor-empty">No listings yet. Create your first product listing above.</div> : <div className="vendor-list">{listings.map(row => <article className="vendor-list-row" key={row.productId}>
        <div className="vendor-list-main"><strong>{row.name}</strong><span>{row.slug} · {row.category} · {row.latestPublishedVersion ? "v" + row.latestPublishedVersion : "No published release"}</span><small>{row.summary}</small></div>
        <div className="vendor-list-state"><span className={"vendor-status-pill " + row.submissionStatus}>{row.submissionStatus}</span><small>{row.isPublished ? "Public" : "Private"}</small></div>
        <div className="vendor-list-actions"><button className="vendor-button" onClick={() => editListing(row)} disabled={busy || row.submissionStatus === "pending"}>Edit</button><button className="vendor-button" onClick={() => setSelectedProduct(row)} disabled={busy || row.submissionStatus === "pending"}>Release</button><button className="vendor-button primary" onClick={() => submitForReview(row)} disabled={busy || row.submissionStatus === "pending" || row.productLifecycleStatus !== "published"}>Submit for review</button></div>
      </article>)}</div>}
      {selectedProduct && <form className="vendor-release-form" onSubmit={uploadRelease}><div><span className="vendor-eyebrow">PRODUCT FACTORY / {selectedProduct.slug}</span><h3>Upload a versioned ZIP release</h3><p>Packages are quarantined, structurally inspected and SHA-256 verified before technical release publication. This does not make the catalogue listing public.</p></div>
        <label>Semantic version<input required maxLength={80} value={version} onChange={e => setVersion(e.target.value)} placeholder="1.0.0" /></label>
        <label>ZIP package<input required type="file" accept=".zip,application/zip" onChange={(e: ChangeEvent<HTMLInputElement>) => setPackageFile(e.target.files?.[0] || null)} /></label>
        <div className="vendor-release-actions"><button className="vendor-button primary" disabled={busy || !packageFile || !version}>{busy ? "Validating package…" : "Validate and publish private release"}</button><button className="vendor-button" type="button" onClick={() => { setSelectedProduct(null); setPackageFile(null); }}>Close</button></div>
      </form>}
    </section>
    <footer className="vendor-footer"><span>Enginexa</span><span>Vendor access is role-checked by the API · Listings remain private until moderator approval</span></footer>
  </main>;
}
