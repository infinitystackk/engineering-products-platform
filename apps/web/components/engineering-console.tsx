"use client";

import { useEffect, useMemo, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { products } from "@/lib/demo-data";
import InfrastructureFactory from "@/components/infrastructure-factory";

type Probe = { status: "available" | "unavailable"; httpStatus: number | null };
type PlatformStatus = {
  checkedAt: string;
  live: Probe;
  ready: Probe;
  catalogue: Probe;
  publishedProductCount: number | null;
};

const statusFor = (id: string) => {
  if (id === "iac") return "Working foundation";
  if (id === "devops") return "Limited foundation";
  if (id === "ai-data") return "Partial foundation";
  return "Not implemented";
};

export default function EngineeringConsole() {
  const pathname = usePathname();
  const router = useRouter();
  const slug = pathname.startsWith("/console/products/") ? pathname.split("/").at(-1) : undefined;
  const selected = products.find((product) => product.id === slug);
  const [status, setStatus] = useState<PlatformStatus | null>(null);
  const [error, setError] = useState(false);
  const [loading, setLoading] = useState(true);
  const [query, setQuery] = useState("");
  const [group, setGroup] = useState("All");

  async function refreshStatus() {
    setLoading(true);
    try {
      const response = await fetch("/api/platform/status", { cache: "no-store" });
      if (!response.ok) throw new Error("Status request failed");
      setStatus(await response.json() as PlatformStatus);
      setError(false);
    } catch {
      setStatus(null);
      setError(true);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => { void refreshStatus(); }, []);

  const badge = (probe?: Probe) => {
    const available = probe?.status === "available";
    return <span className={`ep-badge ${available ? "success" : "warning"}`}>{available ? "Available" : loading ? "Checking" : "Unavailable"}</span>;
  };
  const visibleProducts = useMemo(() => products.filter((product) =>
    (group === "All" || product.group === group) &&
    `${product.name} ${product.description} ${product.group} ${product.capabilities.join(" ")}`.toLowerCase().includes(query.toLowerCase())
  ), [group, query]);

  return <div className="ep-app">
    <aside className="ep-sidebar">
      <button className="ep-brand" onClick={() => router.push("/console")}><span className="ep-brand-mark">EP</span><span>engineering<span>platform</span></span></button>
      <div className="ep-workspace-label">WORKSPACE</div>
      <div className="ep-workspace-switch"><span className="ep-workspace-avatar">E</span><span><strong>Engineering platform</strong><small>Owner-scoped features require sign in</small></span></div>
      <div className="ep-nav-label">PLATFORM</div>
      <nav className="ep-side-nav">
        <button className={!slug && pathname === "/console" ? "active" : ""} onClick={() => router.push("/console")}><span>◫</span>Overview</button>
        <button className={pathname.startsWith("/console/products") ? "active" : ""} onClick={() => router.push("/console/products")}><span>▦</span>Product foundations</button>
        <button onClick={() => router.push("/console/product-factory")}><span>✦</span>Product Factory</button>
        <button onClick={() => router.push("/console/marketplace/products")}><span>▤</span>Marketplace owner</button>
        <button onClick={() => router.push("/console/marketplace/reviews")}><span>◉</span>Marketplace review</button>
        <button onClick={() => router.push("/account")}><span>⚙</span>Account</button>
      </nav>
      <div className="ep-sidebar-bottom"><div className="ep-upgrade-card"><span>DELIVERY STATUS</span><strong>Build on verified<br />capabilities.</strong><small>Unimplemented areas are identified in the catalog.</small></div></div>
    </aside>

    <main className="ep-main">
      <header className="ep-topbar"><div className="ep-breadcrumb"><span>Workspace</span><b>/</b><strong>{selected?.name ?? (slug ? "Product foundations" : "Overview")}</strong></div><div className="ep-top-actions"><a className="ep-avatar" href="/account" aria-label="Account">A</a></div></header>
      {selected?.id === "iac" ? <InfrastructureFactory /> : selected ? <div className="ep-content">
        <div className="ep-welcome"><div><div className="ep-eyebrow"><i /> PRODUCT CAPABILITY STATUS</div><h1>{selected.name}<span className="ep-green">.</span></h1><p>{selected.description}</p></div><span className="ep-badge warning">{statusFor(selected.id)}</span></div>
        <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">IMPLEMENTATION SCOPE</span><h2>Current capability</h2></div></div>
          <p>{selected.id === "ai-data" ? "AI & Data is one product with AIOps, MLOps, LLMOps, and DataOps domains. No solution release is currently approved for public listing; private candidate details remain in the marketplace review workflow." : selected.id === "devops" ? "A pipeline plan validator exists. There is no connected source control, runner, deployment history, or release promotion workflow. Private solution candidates are not listed here." : "This product area is not implemented in the application yet. The catalog text describes intended scope, not working functionality."}</p>
          <p className="ep-helper">No sample telemetry, external integrations, or operational results are displayed here.</p>
          {selected.id === "ai-data" && <a className="ep-text-button" href="/ai-data">Browse the central AI &amp; Data solution catalogue ↗</a>}
        </section>
      </div> : pathname === "/console/products" ? <div className="ep-content">
        <div className="ep-welcome"><div><div className="ep-eyebrow"><i /> PRODUCT CATALOG / CAPABILITY STATUS</div><h1>Product foundations<span className="ep-green">.</span></h1><p>Current implementation status for each engineering product area.</p></div></div>
        <div className="ep-toolbar"><input aria-label="Search products and capabilities" value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Search products and capabilities..." /><select aria-label="Category" value={group} onChange={(event) => setGroup(event.target.value)}><option>All</option>{[...new Set(products.map((product) => product.group))].map((category) => <option key={category}>{category}</option>)}</select></div>
        <div className="ep-catalog-grid">{visibleProducts.map((product) => <article key={product.id} className="ep-panel ep-integration-card">
          <div className="ep-panel-head"><div><span className="ep-eyebrow">{product.group.toUpperCase()}</span><h2>{product.name}</h2></div><span className="ep-badge warning">{statusFor(product.id)}</span></div>
          <p>{product.description}</p><p className="ep-helper">{product.id === "iac" ? "Plan validation and configuration generation are implemented as a limited foundation." : product.id === "devops" ? "A plan validator exists; connected execution and deployment capabilities are not implemented." : "Planned capability; not currently available in this application."}</p>
          {product.id === "iac" && <a className="ep-text-button" href="/console/products/iac">Open foundation ↗</a>}
        </article>)}</div>
      </div> : <div className="ep-content">
        <div className="ep-welcome"><div><div className="ep-eyebrow"><i /> PLATFORM / VERIFIED STATUS</div><h1>Engineering control plane<span className="ep-green">.</span></h1><p>Live checks against the configured API. No simulated operational metrics are shown.</p></div><button className="ep-primary" onClick={() => void refreshStatus()} disabled={loading}>{loading ? "Checking…" : "Refresh status ↻"}</button></div>
        <div className="ep-main-grid">
          <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">API PROCESS</span><h2>Liveness</h2></div>{badge(status?.live)}</div><p>Checks whether the API process responds to its liveness endpoint.</p><small>{status?.live.httpStatus ? `HTTP ${status.live.httpStatus}` : "No response received"}</small></section>
          <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">DEPENDENCIES</span><h2>Readiness</h2></div>{badge(status?.ready)}</div><p>Reports the API readiness endpoint, including configured dependency checks.</p><small>{status?.ready.httpStatus ? `HTTP ${status.ready.httpStatus}` : "No response received"}</small></section>
          <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">PUBLISHED CATALOG</span><h2>Catalogue API</h2></div>{badge(status?.catalogue)}</div><p>{status?.publishedProductCount === null || status?.publishedProductCount === undefined ? "Published product count unavailable." : `${status.publishedProductCount} published products returned by the API.`}</p><small>{status?.catalogue.httpStatus ? `HTTP ${status.catalogue.httpStatus}` : "No response received"}</small></section>
          <section className="ep-panel ep-span-2"><div className="ep-panel-head"><div><span className="ep-eyebrow">IMPLEMENTED WORKFLOWS</span><h2>Available application routes</h2></div></div><div className="ep-action-list"><a href="/console/product-factory">Product Factory workflow ↗</a><a href="/console/marketplace/products">Marketplace owner product management ↗</a><a href="/console/marketplace/reviews">Marketplace release review ↗</a><a href="/console/products">Product implementation status ↗</a></div></section>
          <section className="ep-panel"><div className="ep-panel-head"><div><span className="ep-eyebrow">CHECK DETAILS</span><h2>Probe result</h2></div></div><p>{error ? "The status endpoint could not be reached." : status ? `Last checked ${new Date(status.checkedAt).toLocaleString()}.` : "Waiting for the configured API."}</p><p className="ep-helper">A failed check means unavailable from this web server; it does not identify the underlying cause.</p></section>
        </div>
      </div>}
      <footer className="ep-footer"><span>ENGINEERING PRODUCTS PLATFORM <b>·</b> IMPLEMENTATION STATUS</span><span>{error ? "API status unavailable" : "Status derived from live API probes"}</span></footer>
    </main>
  </div>;
}
