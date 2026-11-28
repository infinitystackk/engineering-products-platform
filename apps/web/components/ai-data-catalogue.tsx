type AIDataCatalogueProps = {
  name: string;
  domains: string[];
};

const labels: Record<string, string> = {
  aiops: "AIOps",
  mlops: "MLOps",
  llmops: "LLMOps",
  dataops: "DataOps",
};

export default function AIDataCatalogue({ name, domains }: AIDataCatalogueProps) {
  return <main className="portfolio-shell ai-data-catalogue">
    <header className="portfolio-header">
      <a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a>
      <div className="portfolio-links"><a className="back-link" href="/products">← Product portfolio</a><a className="back-link" href="/catalogue">Published catalogue ↗</a></div>
    </header>
    <section className="portfolio-hero">
      <span className="eyebrow"><span className="eyebrow-dot" /> ENGINEERING PRODUCT / {name.toUpperCase()}</span>
      <div className="portfolio-hero-grid">
        <div>
          <h1>AI &amp; Data.<br /><em>One product. Four domains.</em></h1>
          <p>AIOps, MLOps, LLMOps and DataOps are solution domains inside one engineering product. Product availability is shown only after a release passes review and publication.</p>
          <p>No AI &amp; Data solution is currently available in the published catalogue. Private candidate details and artifacts are not shown here.</p>
        </div>
        <div className="portfolio-orbit" aria-hidden="true"><div className="portfolio-orbit-ring ring-a"/><div className="portfolio-orbit-ring ring-b"/><div className="portfolio-orbit-core">AI<span>&amp; DATA</span></div><i className="orbit-node node-a"/><i className="orbit-node node-b"/><i className="orbit-node node-c"/></div>
      </div>
    </section>
    <section className="portfolio-content">
      <h2>Product domains</h2>
      <div className="portfolio-grid">{domains.map((domain) => <article className="module-card" key={domain}>
        <div className="module-card-top"><span className="module-glyph">✧</span><span className="module-status">DOMAIN</span></div>
        <span className="module-area">ENGINEERING AI &amp; DATA</span>
        <h2>{labels[domain] ?? domain}</h2>
        <p>This domain is part of the unified product. No separately published solution is available yet.</p>
      </article>)}</div>
      <section className="detail-note"><h2>Release availability</h2><p>The published catalogue and download APIs expose only releases that have passed product review and publisher approval. Package verification alone does not make a candidate public.</p><a href="/catalogue">Browse published products ↗</a></section>
    </section>
    <footer><span>ENGINEERING AI &amp; DATA</span><span>ONE PRODUCT · RELEASE AVAILABILITY SHOWN FROM THE PUBLISHED CATALOGUE</span></footer>
  </main>;
}
