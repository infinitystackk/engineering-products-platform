import MarketplaceAcquireButton from "@/components/marketplace-acquire-button";

export const dynamic = "force-dynamic";

type ProductDetail = {
  slug: string;
  name: string;
  summary: string;
  category: string;
  version: string;
  publishedAtUtc: string;
  pricingModel: string;
  description: string;
  tags: string[];
  screenshots: string[];
  documentationUrls: string[];
  supportedPlatforms: string[];
  dependencies: string[];
  prerequisites: string[];
  compatibility: string[];
  evidenceUrls: string[];
  requiredPermissions: string[];
  thirdPartyDependencies: string[];
  deliverables: string[];
  exclusions: string[];
  supportPolicy: string;
  testScope: string;
  requiredCosts: string;
  rollbackSteps: string;
  licenseName: string;
  licenseTermsUrl: string | null;
  releaseNotes: string;
  vendorSlug: string | null;
  vendorName: string | null;
};

async function getProduct(slug: string): Promise<ProductDetail | null> {
  const baseUrl = process.env.PLATFORM_API_URL ?? "http://localhost:8080";
  const response = await fetch(`${baseUrl}/api/catalogue/products/${encodeURIComponent(slug)}`, { cache: "no-store" });
  if (response.status === 404) return null;
  if (!response.ok) throw new Error(`Catalogue API returned HTTP ${response.status}`);
  return response.json() as Promise<ProductDetail>;
}

export default async function CatalogueProductPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const product = await getProduct(slug);

  if (!product) {
    return (
      <main className="catalogue-detail-shell">
        <section className="state-panel" style={{ maxWidth: 780, margin: "4rem auto" }}>
          <strong>Product not found.</strong>
          <p>The requested catalogue item does not exist or is not yet published.</p>
        </section>
      </main>
    );
  }

  const publishedDate = new Date(product.publishedAtUtc).toLocaleDateString("en-IN", {
    day: "numeric",
    month: "short",
    year: "numeric",
  });

  return (
    <main className="catalogue-detail-shell">
      <header className="site-header">
        <a className="brand" href="/">
          <span className="brand-mark">EP</span>
          <span>Engineering Products<span className="brand-muted"> Platform</span></span>
        </a>
        <nav aria-label="Breadcrumb navigation">
          <a href="/">Storefront</a>
          <a href="/products">Products</a>
          <a href="/console">Console</a>
        </nav>
      </header>

      <section className="catalogue-detail" aria-label={`${product.name} product details`}>
        <div className="detail-header">
          <span className="eyebrow"><span className="eyebrow-dot" /> {product.category.replaceAll("-", " ")}</span>
          <h1>{product.name}</h1>
          <p>{product.summary}</p>
        </div>

        <div className="detail-summary">
          <div className="summary-card">
            <span>Version</span>
            <strong>v{product.version}</strong>
          </div>
          <div className="summary-card">
            <span>Published</span>
            <strong>{publishedDate}</strong>
          </div>
          <div className="summary-card">
            <span>Access</span>
            <strong>Free</strong>
          </div>
        </div>

        <div className="detail-panel">
          <h2>Acquire this solution</h2>
          <p>This MVP is free-only. Acquiring adds the exact published release to your buyer library.</p>
          <MarketplaceAcquireButton slug={product.slug} />
        </div>
        <div className="detail-panel">
          <h2>Release information</h2>
          <ul>
            <li>Package category: {product.category.replaceAll("-", " ")}</li>
            <li>Release version: {product.version}</li>
            <li>Published date: {publishedDate}</li>
            <li>Catalogue visibility: Public</li>
          </ul>
        </div>
      </section>
    </main>
  );
}
