"use client";

import { useMemo, useState } from "react";

type Product = {
  slug: string;
  name: string;
  area: string;
  description: string;
  status: "Foundation" | "Planned";
  glyph: string;
  capabilities: string[];
};

const products: Product[] = [
  { slug: "dataops", name: "DataOps", area: "Data", description: "Version batch pipelines, validate connector contracts and quality rules, and prepare multi-cloud delivery.", status: "Foundation", glyph: "▥", capabilities: ["Pipeline registry", "Data quality", "Tenant secret vault", "Azure / AWS / GCP"] },
  { slug: "devops", name: "DevOps", area: "Delivery", description: "Reusable build, test, release and environment-promotion workflows.", status: "Foundation", glyph: "⌘", capabilities: ["Pipelines", "Approvals", "Artifacts"] },
  { slug: "iac", name: "Infrastructure as Code", area: "Cloud", description: "Composable cloud foundations, policy checks, plan reviews and drift visibility.", status: "Planned", glyph: "⌁", capabilities: ["Terraform", "Bicep", "CloudFormation"] },
  { slug: "argocd", name: "ArgoCD & GitOps", area: "Delivery", description: "Git-driven application delivery, sync health, drift and rollback operations.", status: "Planned", glyph: "⎈", capabilities: ["Sync", "Drift", "Rollback"] },
  { slug: "helm", name: "Helm", area: "Delivery", description: "Chart lifecycle, values validation, release history and safe upgrades.", status: "Planned", glyph: "◈", capabilities: ["Charts", "Values", "Releases"] },
  { slug: "monitoring", name: "Monitoring", area: "Operations", description: "Unified service health, metrics, logs, traces, SLOs and alert workflows.", status: "Planned", glyph: "◉", capabilities: ["Metrics", "Traces", "SLOs"] },
  { slug: "aiops", name: "AIOps", area: "AI & Data", description: "Correlate operational signals and surface explainable incident recommendations.", status: "Planned", glyph: "✳", capabilities: ["Correlation", "Anomaly", "RCA"] },
  { slug: "mlops", name: "MLOps", area: "AI & Data", description: "Register immutable model artifacts, capture evaluation evidence and record controlled environment promotions.", status: "Foundation", glyph: "⌬", capabilities: ["Model registry", "Artifact integrity", "Evaluation evidence", "Environment promotions"] },
  { slug: "llmops", name: "LLMOps", area: "AI & Data", description: "Manage model providers, prompt versions, evaluation, guardrails and cost.", status: "Planned", glyph: "✧", capabilities: ["Models", "Prompts", "Evaluation"] },
  { slug: "dbops", name: "DBOps", area: "Data", description: "Govern database lifecycle, migrations, backups, performance and recovery.", status: "Planned", glyph: "▤", capabilities: ["Migrations", "Backup", "Performance"] },
  { slug: "product-factory", name: "Product Factory", area: "Platform", description: "Build deterministic, validated packages from approved product sources.", status: "Foundation", glyph: "⬡", capabilities: ["Manifest", "Package", "Validate"] },
];

const areas = ["All", "Platform", "Cloud", "Delivery", "AI & Data", "Data", "Operations"];

export default function ProductsPage() {
  const [query, setQuery] = useState("");
  const [area, setArea] = useState("All");
  const filtered = useMemo(() => products.filter(product => {
    const matchesArea = area === "All" || product.area === area;
    const haystack = [product.name, product.description, product.area, ...product.capabilities].join(" ").toLowerCase();
    return matchesArea && haystack.includes(query.toLowerCase().trim());
  }), [area, query]);

  return (
    <main className="portfolio-shell">
      <header className="portfolio-header">
        <a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a>
        <div className="portfolio-links"><a className="back-link" href="/">← Storefront</a><a className="back-link" href="/console">Open demo console ↗</a></div>
      </header>
      <section className="portfolio-hero">
        <span className="eyebrow"><span className="eyebrow-dot" /> ENGINEERING CONTROL PLANE</span>
        <div className="portfolio-hero-grid">
          <div>
            <h1>One platform.<br /><em>Every engineering loop.</em></h1>
            <p>Discover the product portfolio for cloud, delivery, AI and data operations. Each module will share identity, policy, workflows, audit and observability.</p>
          </div>
          <div className="portfolio-orbit" aria-hidden="true"><div className="portfolio-orbit-ring ring-a" /><div className="portfolio-orbit-ring ring-b" /><div className="portfolio-orbit-core">EP<span>CONTROL PLANE</span></div><i className="orbit-node node-a" /><i className="orbit-node node-b" /><i className="orbit-node node-c" /></div>
        </div>
      </section>
      <section className="portfolio-content">
        <div className="portfolio-toolbar">
          <label className="search-box"><span>⌕</span><input aria-label="Search products" placeholder="Search products, capabilities..." value={query} onChange={event => setQuery(event.target.value)} /><kbd>⌘ K</kbd></label>
          <span className="portfolio-count">{filtered.length.toString().padStart(2, "0")} / {products.length.toString().padStart(2, "0")} MODULES</span>
        </div>
        <div className="area-filters" aria-label="Filter by area">
          {areas.map(item => <button key={item} type="button" className={area === item ? "filter-chip active" : "filter-chip"} onClick={() => setArea(item)}>{item}</button>)}
        </div>
        <div className="portfolio-grid">
          {filtered.map((product, index) => <article className="module-card" key={product.slug} style={{ animationDelay: `${index * 45}ms` }}>
            <div className="module-card-top"><span className="module-glyph">{product.glyph}</span><span className={product.status === "Foundation" ? "module-status foundation" : "module-status"}>{product.status}</span></div>
            <span className="module-area">{product.area}</span>
            <h2>{product.name}</h2><p>{product.description}</p>
            <div className="capability-list">{product.capabilities.map(capability => <span key={capability}>{capability}</span>)}</div>
            <div className="module-card-foot"><span>MODULE / {product.slug.toUpperCase()}</span><span>{product.status === "Foundation" ? "IN REPOSITORY" : "ROADMAP"} ↗</span></div>
          </article>)}
        </div>
        {filtered.length === 0 && <div className="state-panel"><strong>No modules match that search.</strong><p>Try another keyword or select a different area.</p></div>}
      </section>
      <footer><span>© 2026 Engineering Products Platform</span><span>FOUNDATIONS AND ROADMAP STATUS ARE SHOWN EXPLICITLY</span></footer>
    </main>
  );
}
