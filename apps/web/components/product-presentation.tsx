type ProductSummary = {
  slug: string;
  name: string;
  summary: string;
  category: string;
  version: string;
  publishedAtUtc: string;
  priceMinorUnits: number;
  currency: string;
};

const previews: Record<string, { src: string; alt: string }> = {
  "sample-cloud-foundation": {
    src: "/products/sample-cloud-foundation.svg",
    alt: "Cloud landing-zone diagram connecting identity, network, workloads, security and operations"
  }
};

const demoDiagrams: Record<string, [string, string, string]> = {
  "pipeline-release-checklist": ["Build", "Verify", "Promote"],
  "terraform-review-kit": ["State", "Plan", "Review"],
  "argocd-sync-runbook": ["Git", "Sync", "Health"],
  "helm-values-workbook": ["Values", "Render", "Release"],
  "slo-alert-playbook": ["Measure", "Alert", "Respond"],
  "data-freshness-workbook": ["Ingest", "Check", "Publish"],
  "model-evaluation-scorecard": ["Baseline", "Evaluate", "Compare"],
  "kubernetes-incident-notes": ["Observe", "Diagnose", "Recover"],
};

export function ProductVisual({ slug, name, compact = false }: { slug: string; name: string; compact?: boolean }) {
  const preview = previews[slug];
  const diagram = demoDiagrams[slug];
  return <div className={compact ? "product-visual product-visual-compact" : "product-visual"}>
    {preview ? <img src={preview.src} alt={preview.alt} loading={compact ? "lazy" : "eager"} /> : diagram
      ? <div className="demo-product-diagram" role="img" aria-label={`${name}: ${diagram.join(", ")}`}>
          {diagram.map((step, index) => <span key={step} aria-hidden="true"><b>0{index + 1}</b>{step}</span>)}
        </div>
      : <div className="product-visual-placeholder" role="img" aria-label={`${name} technical preview is not available`}><span aria-hidden="true">EP</span><small>PREVIEW UNAVAILABLE</small></div>}
  </div>;
}

function formatProductPrice(minorUnits: number, currency: string) {
  try {
    const digits = new Intl.NumberFormat("en", { style: "currency", currency }).resolvedOptions().maximumFractionDigits ?? 2;
    return new Intl.NumberFormat("en-IN", { style: "currency", currency }).format(minorUnits / (10 ** digits));
  } catch {
    return `${currency} ${(minorUnits / 100).toFixed(2)}`;
  }
}

export function MarketplaceProductCard({ product }: { product: ProductSummary }) {
  return <article className="product-card">
    <div className="card-topline"><span className="category">{product.category.replaceAll("-", " ")}</span><span className="version">v{product.version}</span></div>
    <ProductVisual slug={product.slug} name={product.name} compact />
    <h2>{product.name}</h2>
    <p>{product.summary}</p>
    <div className="store-price">{formatProductPrice(product.priceMinorUnits, product.currency)} <span>per release</span></div>
    <div className="card-footer"><span>Published {new Date(product.publishedAtUtc).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" })}</span><a className="included" href={`/products/${encodeURIComponent(product.slug)}`}>View product details ↗</a></div>
  </article>;
}
